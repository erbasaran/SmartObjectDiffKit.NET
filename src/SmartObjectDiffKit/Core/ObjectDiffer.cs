using SmartObjectDiffKit.Configuration;
using SmartObjectDiffKit.Infrastructure;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace SmartObjectDiffKit;

/// <summary>
/// Compares two object graphs and reports their differences.
/// Instances are immutable and can be shared between threads.
/// </summary>
public sealed partial class ObjectDiffer
{
    private readonly DiffOptions _options;
    private readonly StringComparer _stringComparer;
    private readonly bool _normalizeStrings;
    private readonly bool _ignoreNullOrDefault;
    private readonly bool _hasCustomComparers;
    private readonly ConcurrentDictionary<Type, MemberMetadata[]>? _filteredMembers;

    /// <summary>
    /// Initializes a new instance of the <see cref="ObjectDiffer"/> class with the default configuration.
    /// </summary>
    public ObjectDiffer() : this(new DiffOptions())
    {
    }

    /// <param name="options">The options, which must not change afterwards.</param>
    internal ObjectDiffer(DiffOptions options)
    {
        _options = options;
        _stringComparer = options.CreateStringComparer();
        _normalizeStrings = options.TrimStrings || options.NormalizeWhitespace || options.NormalizeLineEndings;
        _ignoreNullOrDefault = options.IgnoreNullValues || options.IgnoreDefaultValues;
        _hasCustomComparers = options.CustomComparers.Count > 0;

        if (options.HasIgnoreRules || options.IgnoreReadOnlyProperties)
            _filteredMembers = new ConcurrentDictionary<Type, MemberMetadata[]>(concurrencyLevel: 1, capacity: 7);
    }

    /// <summary>
    /// Starts configuring a comparison.
    /// </summary>
    /// <returns>A new builder.</returns>
    public static DiffBuilder Create() => new();

    /// <summary>
    /// Compares two object graphs.
    /// </summary>
    /// <param name="expected">The expected, or old, object.</param>
    /// <param name="actual">The actual, or new, object.</param>
    /// <returns>The differences that were found.</returns>
    /// <exception cref="InsufficientExecutionStackException">
    /// The graph is nested too deeply for the current thread, which requires a very large <see cref="DiffBuilder.MaxDepth"/>.
    /// </exception>
    public DiffResult Compare(object? expected, object? actual)
    {
        var start = Stopwatch.GetTimestamp();
#if NET
        var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
#endif
        var context = new ComparisonContext(_options.MaxDepth, _options.MaxDifferences);

        CompareValues(expected, actual, 0, context);

#if NET
        var allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
#else
        const long allocated = 0;
#endif
        var elapsed = TimeSpan.FromTicks(
            (long)((Stopwatch.GetTimestamp() - start) * ((double)TimeSpan.TicksPerSecond / Stopwatch.Frequency)));

        var statistics = new DiffStatistics(
            context.VisitedObjects,
            context.ComparedProperties,
            context.ComparedCollections,
            context.MaxDepthReached,
            allocated);

        return new DiffResult(
            context.Differences,
            elapsed,
            context.VisitedObjects,
            context.ComparedProperties,
            context.MaxDepthReached,
            statistics,
            context.IsDepthLimitReached || context.IsDifferenceLimitReached);
    }

    private void CompareValues(object? expected, object? actual, int depth, ComparisonContext context)
    {
        if (ReferenceEquals(expected, actual))
        {
            if (depth <= _options.MaxDepth)
                context.CountVisited(depth);
            return;
        }

        if (!context.CanDescendTo(depth))
            return;

        context.CountVisited(depth);

        if (expected is null || actual is null)
        {
            AddDifference(context, expected, actual, DifferenceType.NullChanged, depth);
            return;
        }

        var type = expected.GetType();
        var metadata = TypeMetadata.Get(type);

        if (type != actual.GetType())
        {
            // Equal JSON values can be backed by different node types.
            if (metadata.Kind == TypeKind.Json && TypeMetadata.Get(actual.GetType()).Kind == TypeKind.Json)
                CompareJson(ToJsonElement(expected), ToJsonElement(actual), depth, context);
            else
                context.AddDifference(expected, actual, DifferenceType.TypeChanged, DifferenceSeverity.High, depth);
            return;
        }

        if (_hasCustomComparers && _options.CustomComparers.TryGetValue(type, out var customComparer))
        {
            if (!customComparer.AreEqual(expected, actual))
                AddDifference(context, expected, actual, DifferenceType.Modified, depth);
            return;
        }

        if (metadata.Kind == TypeKind.Simple)
        {
            if (!AreSimpleValuesEqual(expected, actual))
                AddDifference(context, expected, actual, DifferenceType.Modified, depth);
            return;
        }

        // Fails with an exception that can be caught, where a stack overflow would end the process.
        RuntimeHelpers.EnsureSufficientExecutionStack();

        if (metadata.IsTracked)
        {
            if (!context.TryEnterPair(expected, actual, depth))
                return;

            CompareContents(expected, actual, metadata, depth, context);
            context.ExitPair(expected, actual);
        }
        else
        {
            CompareContents(expected, actual, metadata, depth, context);
        }
    }

    private void CompareContents(object expected, object actual, TypeMetadata metadata, int depth, ComparisonContext context)
    {
        switch (metadata.Kind)
        {
            case TypeKind.Json:
                CompareJson(ToJsonElement(expected), ToJsonElement(actual), depth, context);
                break;

            case TypeKind.Dictionary:
                CompareDictionaries(expected, actual, metadata, depth, context);
                break;

            case TypeKind.Collection:
                CompareCollections(expected, actual, metadata, depth, context);
                break;

            default:
                CompareMembers(expected, actual, metadata, depth, context);
                break;
        }
    }

    private void CompareMembers(object expected, object actual, TypeMetadata metadata, int depth, ComparisonContext context)
    {
        if (metadata.IsOpaque)
        {
            if (!expected.Equals(actual))
                AddDifference(context, expected, actual, DifferenceType.Modified, depth);
            return;
        }

        var members = GetMembers(metadata);
        var memberDepth = depth + 1;
        if (members.Length == 0 || !context.CanDescendTo(memberDepth))
            return;

        // Custom comparers and ignored values need the boxed value, so only the common case takes the fast path.
        var canCompareDirectly = !_hasCustomComparers && !_ignoreNullOrDefault;
        var pathLength = context.Path.Length;

        foreach (var member in members)
        {
            object? expectedValue, actualValue;
            bool areEqual;

            if (canCompareDirectly && member.IsSimpleValueType)
            {
                areEqual = member.ValuesEqual(expected, actual, out expectedValue, out actualValue);
            }
            else
            {
                expectedValue = member.GetValue(expected);
                actualValue = member.GetValue(actual);

                if (_ignoreNullOrDefault && (IsIgnoredValue(member, expectedValue) || IsIgnoredValue(member, actualValue)))
                    continue;

                areEqual = ReferenceEquals(expectedValue, actualValue)
                    || (canCompareDirectly && expectedValue is string x && actualValue is string y && AreStringsEqual(x, y));
            }

            context.CountProperty();

            if (areEqual)
            {
                context.CountVisited(memberDepth);
                continue;
            }

            AppendMember(context.Path, member.DisplayName);
            CompareValues(expectedValue, actualValue, memberDepth, context);
            context.Path.Length = pathLength;

            if (context.IsStopped)
                return;
        }
    }

    private MemberMetadata[] GetMembers(TypeMetadata metadata)
    {
        if (_filteredMembers is null)
            return metadata.Members;

        return _filteredMembers.TryGetValue(metadata.Type, out var members)
            ? members
            : _filteredMembers.GetOrAdd(metadata.Type, FilterMembers(metadata));
    }

    // Kept apart from GetMembers, which runs for every object and must not allocate a closure.
    private MemberMetadata[] FilterMembers(TypeMetadata metadata) => Array.FindAll(
        metadata.Members,
        m => !(_options.IgnoreReadOnlyProperties && m.IsReadOnly) && !_options.ShouldIgnoreMember(m.Name, metadata.Type));

    private bool IsIgnoredValue(MemberMetadata member, object? value) =>
        (_options.IgnoreNullValues && value is null) || (_options.IgnoreDefaultValues && member.IsDefaultValue(value));

    private bool AreSimpleValuesEqual(object expected, object actual) => expected switch
    {
        string text => AreStringsEqual(text, (string)actual),

        // Uri.Equals ignores parts of the address, such as the fragment.
        Uri uri => uri.OriginalString == ((Uri)actual).OriginalString,

        _ => expected.Equals(actual)
    };

    private bool AreStringsEqual(string expected, string actual)
    {
        if (string.Equals(expected, actual))
            return true;

        return _normalizeStrings
            ? _stringComparer.Equals(_options.NormalizeString(expected), _options.NormalizeString(actual))
            : _stringComparer.Equals(expected, actual);
    }

    private int GetStringHashCode(string value) =>
        _stringComparer.GetHashCode(_normalizeStrings ? _options.NormalizeString(value) : value);

    private void AddDifference(ComparisonContext context, object? expected, object? actual, DifferenceType type, int depth) =>
        context.AddDifference(expected, actual, type, _options.DefaultSeverity, depth);

    private static void AppendMember(StringBuilder path, string name)
    {
        if (path.Length > 0)
            path.Append('.');
        path.Append(name);
    }

    private static void AppendIndex(StringBuilder path, int index) => path.Append('[').Append(index).Append(']');

    private static void AppendKey(StringBuilder path, object key)
    {
        if (key is string text)
            path.Append("[\"").Append(text).Append("\"]");
        else
            path.Append('[').Append(ValueFormatter.Format(key)).Append(']');
    }
}

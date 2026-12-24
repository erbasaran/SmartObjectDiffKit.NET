using SmartObjectDiffKit.Infrastructure;
using System.Collections;

namespace SmartObjectDiffKit;

public sealed partial class ObjectDiffer
{
    // Stand-ins for keys that cannot be used in a dictionary.
    private static readonly object s_nullItem = new();
    private static readonly object s_nullKey = new();

    private void CompareCollections(object expected, object actual, TypeMetadata metadata, int depth, ComparisonContext context)
    {
        context.CountCollection();

        if (expected is Array { Rank: > 1 } expectedArray && !HaveSameShape(expectedArray, (Array)actual))
        {
            AddDifference(context, expected, actual, DifferenceType.CollectionChanged, depth);
            return;
        }

        var expectedItems = metadata.GetElements(expected);
        var actualItems = metadata.GetElements(actual);

        // Some types only look like collections. Newtonsoft's JValue, for example, enumerates as empty.
        if (expectedItems.Count == 0 && actualItems.Count == 0)
        {
            if (metadata.OverridesEquals && !metadata.Type.IsValueType && !expected.Equals(actual))
                AddDifference(context, expected, actual, DifferenceType.Modified, depth);
            return;
        }

        var keyMember = metadata.ElementType is null ? null : TypeMetadata.Get(metadata.ElementType).KeyMember;

        if (keyMember is not null)
            CompareKeyed(expectedItems, actualItems, keyMember, depth, context);
        else if (_options.IgnoreCollectionOrder || metadata.IsSet)
            CompareUnordered(expectedItems, actualItems, depth, context);
        else
            CompareOrdered(expectedItems, actualItems, _hasCustomComparers ? null : metadata.SequenceComparer, depth, context);
    }

    private void CompareOrdered(IList expected, IList actual, SequenceComparer? sequenceComparer, int depth, ComparisonContext context)
    {
        if (context.IsTrial && expected.Count != actual.Count)
        {
            AddDifference(context, expected, actual, DifferenceType.CollectionChanged, depth);
            return;
        }

        var itemDepth = depth + 1;
        var commonCount = Math.Min(expected.Count, actual.Count);
        var pathLength = context.Path.Length;

        if (commonCount > 0 && context.CanDescendTo(itemDepth))
        {
            for (var i = 0; i < commonCount; i++)
            {
                if (sequenceComparer is not null)
                {
                    var next = sequenceComparer.IndexOfDifference(expected, actual, i, commonCount);
                    context.CountVisited(itemDepth, next - i);
                    i = next;
                    if (i == commonCount)
                        break;
                }

                AppendIndex(context.Path, i);
                CompareValues(expected[i], actual[i], itemDepth, context);
                context.Path.Length = pathLength;

                if (context.IsStopped)
                    return;
            }
        }

        for (var i = commonCount; i < expected.Count && !context.IsStopped; i++)
            AddItemDifference(expected[i], null, DifferenceType.Removed, i, itemDepth, context);

        for (var i = commonCount; i < actual.Count && !context.IsStopped; i++)
            AddItemDifference(null, actual[i], DifferenceType.Added, i, itemDepth, context);
    }

    private void CompareUnordered(IList expected, IList actual, int depth, ComparisonContext context)
    {
        if (context.IsTrial && expected.Count != actual.Count)
        {
            AddDifference(context, expected, actual, DifferenceType.CollectionChanged, depth);
            return;
        }

        // Only items with the same hash can be equal, which avoids comparing every item with every other item.
        // Items sharing a hash form a linked list: heads holds the first index and next the following ones.
        var itemDepth = depth + 1;
        var heads = new Dictionary<int, int>(actual.Count);
        var next = new int[actual.Count];
        var isMatched = new bool[actual.Count];

        for (var i = actual.Count - 1; i >= 0; i--)
        {
            var hash = GetMatchHash(actual[i], itemDepth);
            next[i] = heads.TryGetValue(hash, out var head) ? head : -1;
            heads[hash] = i;
        }

        for (var i = 0; i < expected.Count; i++)
        {
            var item = expected[i];
            var hash = GetMatchHash(item, itemDepth);
            var previous = -1;
            var candidate = heads.TryGetValue(hash, out var head) ? head : -1;

            while (candidate >= 0 && !AreEqual(item, actual[candidate], itemDepth, context))
            {
                previous = candidate;
                candidate = next[candidate];
            }

            if (candidate < 0)
            {
                AddItemDifference(item, null, DifferenceType.Removed, i, itemDepth, context);
                if (context.IsStopped)
                    return;
                continue;
            }

            isMatched[candidate] = true;
            if (previous < 0)
                heads[hash] = next[candidate];
            else
                next[previous] = next[candidate];
        }

        for (var i = 0; i < actual.Count && !context.IsStopped; i++)
        {
            if (!isMatched[i])
                AddItemDifference(null, actual[i], DifferenceType.Added, i, itemDepth, context);
        }
    }

    private void CompareKeyed(IList expected, IList actual, MemberMetadata keyMember, int depth, ComparisonContext context)
    {
        // Items sharing a key are matched in order of appearance, using the same linked lists as CompareUnordered.
        var itemDepth = depth + 1;
        var heads = new Dictionary<object, int>(actual.Count, new KeyComparer(this));
        var actualKeys = new object[actual.Count];
        var next = new int[actual.Count];
        var isMatched = new bool[actual.Count];
        var pathLength = context.Path.Length;

        for (var i = actual.Count - 1; i >= 0; i--)
        {
            var key = actualKeys[i] = GetKey(actual[i]);
            next[i] = heads.TryGetValue(key, out var head) ? head : -1;
            heads[key] = i;
        }

        for (var i = 0; i < expected.Count; i++)
        {
            var item = expected[i];
            var key = GetKey(item);

            AppendItemKey(key, i);

            if (heads.TryGetValue(key, out var match) && match >= 0)
            {
                isMatched[match] = true;
                heads[key] = next[match];
                CompareValues(item, actual[match], itemDepth, context);
            }
            else
            {
                AddDifference(context, item, null, DifferenceType.Removed, itemDepth);
            }

            context.Path.Length = pathLength;

            if (context.IsStopped)
                return;
        }

        for (var i = 0; i < actual.Count && !context.IsStopped; i++)
        {
            if (isMatched[i])
                continue;

            AppendItemKey(actualKeys[i], i);
            AddDifference(context, null, actual[i], DifferenceType.Added, itemDepth);
            context.Path.Length = pathLength;
        }

        object GetKey(object? item) => item is null ? s_nullItem : keyMember.GetValue(item) ?? s_nullKey;

        void AppendItemKey(object key, int index)
        {
            if (ReferenceEquals(key, s_nullItem) || ReferenceEquals(key, s_nullKey))
                AppendIndex(context.Path, index);
            else
                AppendKey(context.Path, key);
        }
    }

    private void CompareDictionaries(object expected, object actual, TypeMetadata metadata, int depth, ComparisonContext context)
    {
        context.CountCollection();
        metadata.GetEntries(expected, actual, out var expectedEntries, out var actualEntries);

        var itemDepth = depth + 1;
        var matchedCount = 0;
        var pathLength = context.Path.Length;
        var entries = expectedEntries.GetEnumerator();

        while (entries.MoveNext())
        {
            var key = entries.Key;
            var expectedValue = entries.Value;
            var actualValue = actualEntries[key];

            AppendKey(context.Path, key);

            if (actualValue is null && !actualEntries.Contains(key))
            {
                AddDifference(context, expectedValue, null, DifferenceType.Removed, itemDepth);
            }
            else
            {
                matchedCount++;
                CompareValues(expectedValue, actualValue, itemDepth, context);
            }

            context.Path.Length = pathLength;

            if (context.IsStopped)
                return;
        }

        if (matchedCount == actualEntries.Count)
            return;

        entries = actualEntries.GetEnumerator();
        while (entries.MoveNext() && !context.IsStopped)
        {
            if (expectedEntries.Contains(entries.Key))
                continue;

            AppendKey(context.Path, entries.Key);
            AddDifference(context, null, entries.Value, DifferenceType.Added, itemDepth);
            context.Path.Length = pathLength;
        }
    }

    private void AddItemDifference(object? expected, object? actual, DifferenceType type, int index, int depth, ComparisonContext context)
    {
        var pathLength = context.Path.Length;
        AppendIndex(context.Path, index);
        AddDifference(context, expected, actual, type, depth);
        context.Path.Length = pathLength;
    }

    private bool AreEqual(object? expected, object? actual, int depth, ComparisonContext context)
    {
        var trial = context.BeginTrial();
        CompareValues(expected, actual, depth, context);
        return context.EndTrial(trial);
    }

    /// <summary>
    /// Computes a hash that is the same for any two items the comparison considers equal.
    /// Only values that are cheap to read contribute to it.
    /// </summary>
    private int GetMatchHash(object? item, int depth)
    {
        if (item is null || depth > _options.MaxDepth)
            return 0;

        var type = item.GetType();
        if (HasCustomComparer(type))
            return type.GetHashCode();

        var metadata = TypeMetadata.Get(type);

        switch (metadata.Kind)
        {
            case TypeKind.Simple:
                return GetSimpleHashCode(item);

            case TypeKind.Json:
                return GetJsonMatchHash(ToJsonElement(item), depth);

            // Reading the count of an uninitialized struct collection can throw.
            case TypeKind.Collection when item is ICollection collection && !type.IsValueType:
                return CombineHashCodes(type.GetHashCode(), collection.Count);

            case TypeKind.Complex when !_ignoreNullOrDefault && depth < _options.MaxDepth:
                var hash = type.GetHashCode();
                foreach (var member in GetMembers(metadata))
                {
                    if (member.IsSimple && !HasCustomComparer(Nullable.GetUnderlyingType(member.ValueType) ?? member.ValueType))
                        hash = CombineHashCodes(hash, member.GetValue(item) is { } value ? GetSimpleHashCode(value) : 0);
                }

                return hash;

            default:
                return type.GetHashCode();
        }
    }

    private bool HasCustomComparer(Type type) => _hasCustomComparers && _options.CustomComparers.ContainsKey(type);

    private int GetSimpleHashCode(object value) => value is string text ? GetStringHashCode(text) : value.GetHashCode();

    private static int CombineHashCodes(int first, int second) => unchecked((first * 397) ^ second);

    private static bool HaveSameShape(Array expected, Array actual)
    {
        for (var dimension = 0; dimension < expected.Rank; dimension++)
        {
            if (expected.GetLength(dimension) != actual.GetLength(dimension))
                return false;
        }

        return true;
    }

    /// <summary>
    /// Matches string keys the way string values are compared, so that options such as CaseInsensitive apply to them.
    /// </summary>
    private sealed class KeyComparer(ObjectDiffer differ) : IEqualityComparer<object>
    {
        public new bool Equals(object? x, object? y) =>
            x is string first && y is string second ? differ.AreStringsEqual(first, second) : object.Equals(x, y);

        public int GetHashCode(object key) => differ.GetSimpleHashCode(key);
    }
}

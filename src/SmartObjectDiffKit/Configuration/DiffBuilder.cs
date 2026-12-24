using SmartObjectDiffKit.Comparers;
using System.Linq.Expressions;

namespace SmartObjectDiffKit.Configuration;

/// <summary>
/// Fluent builder for configuring object comparison options.
/// </summary>
public sealed class DiffBuilder
{
    private readonly DiffOptions _options = new();

    /// <summary>
    /// Ignores every property or field with the given name, whatever type declares it.
    /// </summary>
    /// <param name="propertyName">The name of the property to ignore.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreProperty(string propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
            throw new ArgumentException("Property name cannot be null or empty.", nameof(propertyName));

        _options.IgnoredPropertyNames.Add(propertyName);
        return this;
    }

    /// <summary>
    /// Ignores a property or field of a specific type and of the types derived from it.
    /// </summary>
    /// <typeparam name="T">The type containing the property.</typeparam>
    /// <param name="expression">An expression selecting the property to ignore, such as <c>x => x.Id</c>.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreProperty<T>(Expression<Func<T, object?>> expression)
    {
        if (expression == null)
            throw new ArgumentNullException(nameof(expression));

        _options.IgnoredMembers.Add(GetMember(expression));
        return this;
    }

    /// <summary>
    /// Ignores properties matching a predicate.
    /// </summary>
    /// <param name="predicate">
    /// A predicate that receives the property name and the type of the object being compared. Its result is cached,
    /// so it must always return the same result for the same arguments.
    /// </param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreProperty(Func<string, Type, bool> predicate)
    {
        if (predicate == null)
            throw new ArgumentNullException(nameof(predicate));

        _options.IgnoredPropertyPredicates.Add(predicate);
        return this;
    }

    /// <summary>
    /// Ignores collection order during comparison. Sets are always compared without regard to order.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreCollectionOrder()
    {
        _options.IgnoreCollectionOrder = true;
        return this;
    }

    /// <summary>
    /// Trims strings before comparison.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder TrimStrings()
    {
        _options.TrimStrings = true;
        return this;
    }

    /// <summary>
    /// Uses case-insensitive string comparison.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder CaseInsensitive()
    {
        _options.CaseInsensitiveStrings = true;
        return this;
    }

    /// <summary>
    /// Normalizes whitespace in strings before comparison.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder NormalizeWhitespace()
    {
        _options.NormalizeWhitespace = true;
        return this;
    }

    /// <summary>
    /// Normalizes line endings in strings before comparison.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder NormalizeLineEndings()
    {
        _options.NormalizeLineEndings = true;
        return this;
    }

    /// <summary>
    /// Ignores a property when its value is null on either side.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreNullValues()
    {
        _options.IgnoreNullValues = true;
        return this;
    }

    /// <summary>
    /// Ignores a property when it has the default value of its type, such as 0 or null, on either side.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreDefaultValues()
    {
        _options.IgnoreDefaultValues = true;
        return this;
    }

    /// <summary>
    /// Ignores read-only properties.
    /// </summary>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder IgnoreReadOnlyProperties()
    {
        _options.IgnoreReadOnlyProperties = true;
        return this;
    }

    /// <summary>
    /// Sets the maximum depth for object graph traversal. The default is 32.
    /// Values nested more deeply are not compared, which <see cref="DiffResult.IsTruncated"/> reports.
    /// </summary>
    /// <param name="depth">The maximum depth.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder MaxDepth(int depth)
    {
        if (depth < 1)
            throw new ArgumentOutOfRangeException(nameof(depth), "Maximum depth must be at least 1.");

        _options.MaxDepth = depth;
        return this;
    }

    /// <summary>
    /// Stops the comparison once the given number of differences has been found. The default is unlimited.
    /// </summary>
    /// <param name="count">The maximum number of differences to report.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder MaxDifferences(int count)
    {
        if (count < 1)
            throw new ArgumentOutOfRangeException(nameof(count), "Maximum differences must be at least 1.");

        _options.MaxDifferences = count;
        return this;
    }

    /// <summary>
    /// Compares strings by the rules of a culture instead of by their character codes.
    /// </summary>
    /// <param name="culture">The culture to use.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder UseCulture(System.Globalization.CultureInfo culture)
    {
        _options.CultureInfo = culture ?? throw new ArgumentNullException(nameof(culture));
        return this;
    }

    /// <summary>
    /// Registers a custom comparer for a specific type. It is used for values of exactly that type, not of derived types.
    /// </summary>
    /// <typeparam name="T">The type to compare.</typeparam>
    /// <param name="comparer">The custom comparer.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder UseComparer<T>(ICustomComparer comparer)
    {
        if (comparer == null)
            throw new ArgumentNullException(nameof(comparer));

        // A nullable value is seen as its underlying type once it is boxed.
        _options.CustomComparers[Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T)] = comparer;
        return this;
    }

    /// <summary>
    /// Registers a strongly typed comparer for a specific type. It is used for values of exactly that type, not of derived types.
    /// </summary>
    /// <typeparam name="T">The type to compare.</typeparam>
    /// <param name="comparer">The comparer.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder UseComparer<T>(IValueComparer<T> comparer)
    {
        if (comparer == null)
            throw new ArgumentNullException(nameof(comparer));

        return UseComparer<T>(new ValueComparerAdapter<T>(comparer));
    }

    /// <summary>
    /// Sets the default severity for differences.
    /// </summary>
    /// <param name="severity">The default severity.</param>
    /// <returns>The current builder instance.</returns>
    public DiffBuilder WithDefaultSeverity(DifferenceSeverity severity)
    {
        _options.DefaultSeverity = severity;
        return this;
    }

    /// <summary>
    /// Builds an <see cref="ObjectDiffer"/> with the current configuration. Later changes to this builder do not affect it.
    /// </summary>
    /// <returns>A configured <see cref="ObjectDiffer"/>.</returns>
    public ObjectDiffer Build()
    {
        return new ObjectDiffer(_options.Clone());
    }

    /// <summary>
    /// Compares two objects using the current configuration.
    /// </summary>
    /// <param name="expected">The expected object.</param>
    /// <param name="actual">The actual object.</param>
    /// <returns>The diff result.</returns>
    public DiffResult Compare(object? expected, object? actual)
    {
        // The options cannot change while this temporary instance is in use, so they are not copied.
        return new ObjectDiffer(_options).Compare(expected, actual);
    }

    private static (Type Type, string Name) GetMember<T>(Expression<Func<T, object?>> expression)
    {
        var body = expression.Body;

        if (body is UnaryExpression unary)
            body = unary.Operand;

        if (body is MemberExpression { Expression: { } owner } member)
            return (owner.Type, member.Member.Name);

        throw new ArgumentException("Expression must be a member access expression.", nameof(expression));
    }

    private sealed class ValueComparerAdapter<T>(IValueComparer<T> comparer) : ICustomComparer
    {
        public bool AreEqual(object? x, object? y) => comparer.AreEqual((T?)x, (T?)y);
    }
}

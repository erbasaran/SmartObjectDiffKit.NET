using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SmartObjectDiffKit.Infrastructure;

/// <summary>
/// Specifies how values of a type are compared.
/// </summary>
internal enum TypeKind
{
    /// <summary>Compared as a single unit.</summary>
    Simple,

    /// <summary>A System.Text.Json value.</summary>
    Json,

    /// <summary>Compared entry by entry.</summary>
    Dictionary,

    /// <summary>Compared element by element.</summary>
    Collection,

    /// <summary>Compared member by member.</summary>
    Complex
}

/// <summary>
/// Everything the comparison needs to know about a type, computed once per type.
/// </summary>
internal sealed class TypeMetadata
{
    private static readonly ConcurrentDictionary<Type, TypeMetadata> s_cache = new();

    private readonly Func<object, IDictionary>? _dictionaryConverter;
    private readonly Func<object, object?>? _keyComparerGetter;
    private readonly Func<object, object?>? _arrayConverter;
    private readonly object? _defaultCollection;

    private TypeMetadata(Type type)
    {
        Type = type;
        Kind = GetKind(type);
        OverridesEquals = type.GetMethod(nameof(Equals), [typeof(object)])?.DeclaringType is { } declaringType
            && declaringType != typeof(object)
            && declaringType != typeof(ValueType);

        switch (Kind)
        {
            case TypeKind.Dictionary:
                _keyComparerGetter = BuildKeyComparerGetter(type);
                _dictionaryConverter = BuildDictionaryConverter(type);
                break;

            case TypeKind.Collection:
                var isMemory = IsMemory(type);
                ElementType = isMemory ? type.GetGenericArguments()[0] : GetElementType(type);
                IsSet = GetGenericInterface(type, typeof(ISet<>)) is not null;
                _arrayConverter = isMemory ? BuildArrayConverter(type) : null;
                _defaultCollection = GetDefaultValue(type);
                if (ElementType is not null)
                    SequenceComparer = SequenceComparer.TryCreate(isMemory ? ElementType.MakeArrayType() : type, ElementType);
                break;

            case TypeKind.Complex:
                Members = BuildMembers(type, out var hasPublicState);
                KeyMember = Array.Find(Members, static m => m.IsKey);
                IsOpaque = !hasPublicState && (type.IsValueType || OverridesEquals);
                break;
        }

        // Objects whose members are all simple cannot take part in a cycle and are cheap to compare again.
        IsTracked = !type.IsValueType
            && (Kind is TypeKind.Dictionary or TypeKind.Collection
                || (Kind == TypeKind.Complex && Array.Exists(Members, static m => !m.IsSimple)));
    }

    public Type Type { get; }
    public TypeKind Kind { get; }
    public bool OverridesEquals { get; }

    /// <summary>Gets a value indicating whether pairs of this type must be remembered during a comparison.</summary>
    public bool IsTracked { get; }

    /// <summary>Gets a value indicating whether the type hides its state, so only Equals can compare it.</summary>
    public bool IsOpaque { get; }

    /// <summary>Gets the compared members in report order.</summary>
    public MemberMetadata[] Members { get; } = [];

    /// <summary>Gets the member marked with <see cref="DiffKeyAttribute"/>.</summary>
    public MemberMetadata? KeyMember { get; }

    public Type? ElementType { get; }
    public bool IsSet { get; }
    public SequenceComparer? SequenceComparer { get; }

    public static TypeMetadata Get(Type type) => s_cache.GetOrAdd(type, static t => new TypeMetadata(t));

    /// <summary>
    /// Determines whether values of the type are compared as a single unit.
    /// </summary>
    public static bool IsSimpleType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;

        if (type.IsValueType)
            return type.IsPrimitive || type.IsEnum || IsFrameworkScalar(type);

        return type == typeof(string)
            || typeof(Uri).IsAssignableFrom(type)
            || typeof(Version).IsAssignableFrom(type)
            || typeof(MemberInfo).IsAssignableFrom(type)
            || typeof(Assembly).IsAssignableFrom(type)
            || typeof(Delegate).IsAssignableFrom(type)
            || typeof(CultureInfo).IsAssignableFrom(type)
            || typeof(TimeZoneInfo).IsAssignableFrom(type)
            || typeof(Encoding).IsAssignableFrom(type)
            || typeof(IPAddress).IsAssignableFrom(type);
    }

    /// <summary>
    /// Returns <c>default(T)</c>. Activator.CreateInstance would run a struct's parameterless constructor instead.
    /// </summary>
    public static object? GetDefaultValue(Type type) =>
        type.IsValueType ? Array.CreateInstance(type, 1).GetValue(0) : null;

    /// <summary>
    /// Returns the elements as an indexable list, copying them only when the collection has no indexer.
    /// </summary>
    public IList GetElements(object collection)
    {
        // An uninitialized struct collection, such as default(ImmutableArray<T>), throws when it is enumerated.
        if (_defaultCollection is not null && _defaultCollection.Equals(collection))
            return Array.Empty<object>();

        if (_arrayConverter is not null)
            return (IList)_arrayConverter(collection)!;

        if (collection is IList list && collection is not Array { Rank: > 1 })
            return list;

        var elements = new List<object?>(collection is ICollection { Count: var count } ? count : 0);
        foreach (var element in (IEnumerable)collection)
            elements.Add(element);

        return elements;
    }

    /// <summary>
    /// Returns views of both dictionaries that agree on key equality.
    /// </summary>
    public void GetEntries(object expected, object actual, out IDictionary expectedEntries, out IDictionary actualEntries)
    {
        if (_dictionaryConverter is not null)
        {
            expectedEntries = _dictionaryConverter(expected);
            actualEntries = _dictionaryConverter(actual);
            return;
        }

        expectedEntries = (IDictionary)expected;
        actualEntries = (IDictionary)actual;

        if (_keyComparerGetter?.Invoke(expected) is { } comparer && comparer.Equals(_keyComparerGetter(actual)))
            return;

        // The dictionaries may disagree on which keys are equal, so neither can be trusted to look up the other's keys.
        expectedEntries = CopyEntries(expectedEntries);
        actualEntries = CopyEntries(actualEntries);
    }

    private static TypeKind GetKind(Type type)
    {
        if (type == typeof(JsonElement) || typeof(JsonNode).IsAssignableFrom(type))
            return TypeKind.Json;

        if (IsSimpleType(type))
            return TypeKind.Simple;

        if (typeof(IDictionary).IsAssignableFrom(type) || GetPairInterface(type) is not null)
            return TypeKind.Dictionary;

        return typeof(IEnumerable).IsAssignableFrom(type) || IsMemory(type)
            ? TypeKind.Collection
            : TypeKind.Complex;
    }

    // Covers decimal, DateTime, Guid, DateOnly, Half, Int128, BigInteger and so on, including types that
    // do not exist in the target framework this library was compiled for.
    private static bool IsFrameworkScalar(Type type) =>
        !type.IsGenericType
        && type.Namespace is { } ns
        && (ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal))
        && typeof(IEquatable<>).MakeGenericType(type).IsAssignableFrom(type);

    private static bool IsMemory(Type type) =>
        type.IsGenericType
        && type.GetGenericTypeDefinition() is var definition
        && (definition == typeof(Memory<>) || definition == typeof(ReadOnlyMemory<>));

    private static Type? GetElementType(Type type) =>
        type.IsArray ? type.GetElementType() : GetGenericInterface(type, typeof(IEnumerable<>))?.GetGenericArguments()[0];

    private static Type? GetPairInterface(Type type) =>
        GetGenericInterface(type, typeof(IDictionary<,>)) ?? GetGenericInterface(type, typeof(IReadOnlyDictionary<,>));

    private static Type? GetGenericInterface(Type type, Type definition) =>
        Array.Find(type.GetInterfaces(), i => i.IsGenericType && i.GetGenericTypeDefinition() == definition);

    private static MemberMetadata[] BuildMembers(Type type, out bool hasPublicState)
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance;
        var candidates = new Dictionary<string, MemberInfo>(StringComparer.Ordinal);

        // Reflection does not report the members an interface inherits.
        var properties = type.IsInterface
            ? type.GetInterfaces().Prepend(type).SelectMany(static i => i.GetProperties(Flags))
            : type.GetProperties(Flags);

        foreach (var property in properties)
        {
            if (property.CanRead && property.GetIndexParameters().Length == 0 && CanBeBoxed(property.PropertyType))
                AddMostDerived(property);
        }

        foreach (var field in type.GetFields(Flags))
        {
            if (CanBeBoxed(field.FieldType))
                AddMostDerived(field);
        }

        hasPublicState = candidates.Count > 0;

        return candidates.Values
            .Where(static m => m.GetCustomAttribute<DiffIgnoreAttribute>(true) is null)
            .Select(static m => m is PropertyInfo property
                ? new MemberMetadata(property, property.PropertyType, !property.CanWrite)
                : new MemberMetadata(m, ((FieldInfo)m).FieldType, ((FieldInfo)m).IsInitOnly))
            .OrderBy(static m => m.Order)
            .ThenBy(static m => m.Name, StringComparer.Ordinal)
            .ToArray();

        // A member declared with "new" hides the inherited member of the same name.
        void AddMostDerived(MemberInfo member)
        {
            if (!candidates.TryGetValue(member.Name, out var existing)
                || member.DeclaringType!.IsSubclassOf(existing.DeclaringType!))
            {
                candidates[member.Name] = member;
            }
        }
    }

    // References, pointers and ref structs such as Span<T> cannot be stored in an object.
    private static bool CanBeBoxed(Type type) =>
        !type.IsByRef
        && !type.IsPointer
#if NET
        && !type.IsByRefLike;
#else
        && !type.CustomAttributes.Any(static a => a.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute");
#endif

    private static Func<object, object?>? BuildKeyComparerGetter(Type type)
    {
        var property = type.GetProperty("Comparer") ?? type.GetProperty("KeyComparer");
        return property is null ? null : property.GetValue;
    }

    private static Func<object, IDictionary>? BuildDictionaryConverter(Type type)
    {
        if (typeof(IDictionary).IsAssignableFrom(type))
            return null;

        return (Func<object, IDictionary>)typeof(TypeMetadata)
            .GetMethod(nameof(CopyPairs), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(GetPairInterface(type)!.GetGenericArguments())
            .CreateDelegate(typeof(Func<object, IDictionary>));
    }

    private static Func<object, object?> BuildArrayConverter(Type type)
    {
        var instance = Expression.Parameter(typeof(object), "instance");
        var body = Expression.Call(Expression.Convert(instance, type), type.GetMethod("ToArray")!);
        return Expression.Lambda<Func<object, object?>>(body, instance).Compile();
    }

    private static IDictionary CopyPairs<TKey, TValue>(object source)
    {
        var entries = new Dictionary<object, object?>();
        foreach (var pair in (IEnumerable<KeyValuePair<TKey, TValue>>)source)
            entries[pair.Key!] = pair.Value;

        return entries;
    }

    private static IDictionary CopyEntries(IDictionary source)
    {
        var entries = new Dictionary<object, object?>(source.Count);
        var enumerator = source.GetEnumerator();
        while (enumerator.MoveNext())
            entries[enumerator.Key] = enumerator.Value;

        return entries;
    }
}

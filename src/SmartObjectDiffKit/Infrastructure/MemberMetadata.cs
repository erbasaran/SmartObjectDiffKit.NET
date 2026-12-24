using System.Reflection;

namespace SmartObjectDiffKit.Infrastructure;

/// <summary>
/// Describes a public instance property or field that takes part in the comparison.
/// </summary>
internal sealed class MemberMetadata
{
    private readonly MemberInfo _member;
    private readonly object? _defaultValue;
    private MemberAccessor? _accessor;

    public MemberMetadata(MemberInfo member, Type valueType, bool isReadOnly)
    {
        _member = member;
        _defaultValue = TypeMetadata.GetDefaultValue(valueType);
        Name = member.Name;
        DisplayName = member.GetCustomAttribute<DiffDisplayNameAttribute>(true)?.DisplayName ?? member.Name;
        Order = member.GetCustomAttribute<DiffOrderAttribute>(true)?.Order ?? int.MaxValue;
        IsKey = member.GetCustomAttribute<DiffKeyAttribute>(true) is not null;
        IsReadOnly = isReadOnly;
        IsSimple = TypeMetadata.IsSimpleType(valueType);
        IsSimpleValueType = IsSimple && valueType.IsValueType;
        ValueType = valueType;
    }

    public string Name { get; }
    public string DisplayName { get; }
    public int Order { get; }
    public bool IsKey { get; }
    public bool IsReadOnly { get; }
    public Type ValueType { get; }

    /// <summary>Gets a value indicating whether every possible value is compared as a single unit.</summary>
    public bool IsSimple { get; }

    /// <summary>Gets a value indicating whether <see cref="ValuesEqual"/> can be used.</summary>
    public bool IsSimpleValueType { get; }

    // Created on first use, because ignored members never need one. A race only creates it twice.
    private MemberAccessor Accessor => _accessor ??= MemberAccessor.Create(_member, ValueType);

    public object? GetValue(object instance) => Accessor.GetValue(instance);

    public bool ValuesEqual(object expected, object actual, out object? expectedValue, out object? actualValue) =>
        Accessor.ValuesEqual(expected, actual, out expectedValue, out actualValue);

    public bool IsDefaultValue(object? value) => Equals(value, _defaultValue);
}

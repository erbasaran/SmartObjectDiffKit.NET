using System.Linq.Expressions;
using System.Reflection;

namespace SmartObjectDiffKit.Infrastructure;

/// <summary>
/// Reads a member without the cost of reflection.
/// </summary>
internal abstract class MemberAccessor
{
    public abstract object? GetValue(object instance);

    /// <summary>
    /// Reads the member from two objects and compares the values. They are only boxed, and handed back, when they differ.
    /// </summary>
    public abstract bool ValuesEqual(object expected, object actual, out object? expectedValue, out object? actualValue);

    public static MemberAccessor Create(MemberInfo member, Type valueType)
    {
        var ownerType = member.DeclaringType!;

        // A delegate bound to the getter is far cheaper to create than a compiled expression, but
        // only exists for properties, and only takes the instance as an object reference for classes.
        if (member is PropertyInfo property && !ownerType.IsValueType)
        {
            return (MemberAccessor)Activator.CreateInstance(
                typeof(PropertyAccessor<,>).MakeGenericType(ownerType, valueType), property.GetGetMethod(nonPublic: true))!;
        }

        return (MemberAccessor)Activator.CreateInstance(typeof(ExpressionAccessor<>).MakeGenericType(valueType), member)!;
    }

    private static bool AreEqual<TValue>(TValue expected, TValue actual, out object? expectedValue, out object? actualValue)
    {
        if (EqualityComparer<TValue>.Default.Equals(expected, actual))
        {
            expectedValue = null;
            actualValue = null;
            return true;
        }

        expectedValue = expected;
        actualValue = actual;
        return false;
    }

    private sealed class PropertyAccessor<TOwner, TValue>(MethodInfo getMethod) : MemberAccessor
        where TOwner : class
    {
        private readonly Func<TOwner, TValue> _getter =
            (Func<TOwner, TValue>)getMethod.CreateDelegate(typeof(Func<TOwner, TValue>));

        public override object? GetValue(object instance) => _getter((TOwner)instance);

        public override bool ValuesEqual(object expected, object actual, out object? expectedValue, out object? actualValue) =>
            AreEqual(_getter((TOwner)expected), _getter((TOwner)actual), out expectedValue, out actualValue);
    }

    private sealed class ExpressionAccessor<TValue>(MemberInfo member) : MemberAccessor
    {
        private readonly Func<object, TValue> _getter = Compile(member);

        public override object? GetValue(object instance) => _getter(instance);

        public override bool ValuesEqual(object expected, object actual, out object? expectedValue, out object? actualValue) =>
            AreEqual(_getter(expected), _getter(actual), out expectedValue, out actualValue);

        private static Func<object, TValue> Compile(MemberInfo member)
        {
            var owner = member.DeclaringType!;
            var instance = Expression.Parameter(typeof(object), "instance");
            var typed = owner.IsValueType ? Expression.Unbox(instance, owner) : Expression.Convert(instance, owner);
            return Expression.Lambda<Func<object, TValue>>(Expression.MakeMemberAccess(typed, member), instance).Compile();
        }
    }
}

#if NET
using System.Runtime.InteropServices;
#endif

namespace SmartObjectDiffKit.Infrastructure;

/// <summary>
/// Skips over equal runs in arrays and lists of simple value types without boxing the elements.
/// </summary>
internal abstract class SequenceComparer
{
    /// <summary>
    /// Returns the index of the first differing element in [<paramref name="start"/>, <paramref name="end"/>),
    /// or <paramref name="end"/> when there is none.
    /// </summary>
    public abstract int IndexOfDifference(object expected, object actual, int start, int end);

    /// <summary>
    /// Creates a comparer for <c>T[]</c> and <c>List&lt;T&gt;</c>, or returns null for any other collection.
    /// </summary>
    public static SequenceComparer? TryCreate(Type collectionType, Type elementType)
    {
        if (!elementType.IsValueType || !TypeMetadata.IsSimpleType(elementType))
            return null;

        var isSupported = collectionType == elementType.MakeArrayType()
            || collectionType == typeof(List<>).MakeGenericType(elementType);

        return isSupported
            ? (SequenceComparer)Activator.CreateInstance(typeof(Typed<>).MakeGenericType(elementType))!
            : null;
    }

    private sealed class Typed<T> : SequenceComparer
    {
        public override int IndexOfDifference(object expected, object actual, int start, int end)
        {
#if NET
            var x = AsSpan(expected).Slice(start, end - start);
            var y = AsSpan(actual).Slice(start, end - start);
            return start + x.CommonPrefixLength(y);
#else
            var x = (IList<T>)expected;
            var y = (IList<T>)actual;
            var comparer = EqualityComparer<T>.Default;

            while (start < end && comparer.Equals(x[start], y[start]))
                start++;

            return start;
#endif
        }

#if NET
        private static ReadOnlySpan<T> AsSpan(object sequence) =>
            sequence is T[] array ? array : CollectionsMarshal.AsSpan((List<T>)sequence);
#endif
    }
}

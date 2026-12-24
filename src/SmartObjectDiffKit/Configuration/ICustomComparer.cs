namespace SmartObjectDiffKit.Configuration;

/// <summary>
/// Decides whether two values are equal, replacing the built-in comparison for the type it is registered for.
/// </summary>
public interface ICustomComparer
{
    /// <summary>
    /// Compares two values. Both are non-null and of the type the comparer is registered for.
    /// </summary>
    /// <param name="x">The expected value.</param>
    /// <param name="y">The actual value.</param>
    /// <returns>True if the values are equal; otherwise, false.</returns>
    bool AreEqual(object? x, object? y);
}

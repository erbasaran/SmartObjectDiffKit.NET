using System.Globalization;
using System.Text;

namespace SmartObjectDiffKit.Configuration;

/// <summary>
/// Holds the comparison settings collected by <see cref="DiffBuilder"/>.
/// </summary>
public sealed class DiffOptions
{
    internal HashSet<string> IgnoredPropertyNames { get; private set; } = new(StringComparer.OrdinalIgnoreCase);
    internal List<(Type Type, string Name)> IgnoredMembers { get; private set; } = [];
    internal List<Func<string, Type, bool>> IgnoredPropertyPredicates { get; private set; } = [];
    internal Dictionary<Type, ICustomComparer> CustomComparers { get; private set; } = [];
    internal bool IgnoreCollectionOrder { get; set; }
    internal bool TrimStrings { get; set; }
    internal bool CaseInsensitiveStrings { get; set; }
    internal bool NormalizeWhitespace { get; set; }
    internal bool NormalizeLineEndings { get; set; }
    internal bool IgnoreNullValues { get; set; }
    internal bool IgnoreDefaultValues { get; set; }
    internal bool IgnoreReadOnlyProperties { get; set; }
    internal int MaxDepth { get; set; } = 32;
    internal int MaxDifferences { get; set; } = int.MaxValue;
    internal CultureInfo? CultureInfo { get; set; }
    internal DifferenceSeverity DefaultSeverity { get; set; } = DifferenceSeverity.Medium;

    internal bool HasIgnoreRules =>
        IgnoredPropertyNames.Count > 0 || IgnoredMembers.Count > 0 || IgnoredPropertyPredicates.Count > 0;

    internal DiffOptions Clone()
    {
        var clone = (DiffOptions)MemberwiseClone();
        clone.IgnoredPropertyNames = new HashSet<string>(IgnoredPropertyNames, IgnoredPropertyNames.Comparer);
        clone.IgnoredMembers = [.. IgnoredMembers];
        clone.IgnoredPropertyPredicates = [.. IgnoredPropertyPredicates];
        clone.CustomComparers = new Dictionary<Type, ICustomComparer>(CustomComparers);
        return clone;
    }

    internal bool ShouldIgnoreMember(string name, Type type)
    {
        if (IgnoredPropertyNames.Contains(name))
            return true;

        foreach (var (ignoredType, ignoredName) in IgnoredMembers)
        {
            if (ignoredName == name && ignoredType.IsAssignableFrom(type))
                return true;
        }

        foreach (var predicate in IgnoredPropertyPredicates)
        {
            if (predicate(name, type))
                return true;
        }

        return false;
    }

    internal StringComparer CreateStringComparer()
    {
        if (CultureInfo is not null)
            return StringComparer.Create(CultureInfo, CaseInsensitiveStrings);

        return CaseInsensitiveStrings ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    }

    internal string NormalizeString(string value)
    {
        if (NormalizeLineEndings && value.IndexOf('\r') >= 0)
            value = value.Replace("\r\n", "\n").Replace('\r', '\n');

        if (TrimStrings)
            value = value.Trim();

        return NormalizeWhitespace ? CollapseWhitespace(value) : value;
    }

    private static string CollapseWhitespace(string value)
    {
        StringBuilder? result = null;
        var previousIsWhitespace = false;

        for (var i = 0; i < value.Length; i++)
        {
            var c = value[i];
            var isWhitespace = char.IsWhiteSpace(c);

            // Copy only once the first character that has to change is found.
            if (result is null && isWhitespace && (previousIsWhitespace || c != ' '))
                result = new StringBuilder(value, 0, i, value.Length);

            if (!isWhitespace)
                result?.Append(c);
            else if (!previousIsWhitespace)
                result?.Append(' ');

            previousIsWhitespace = isWhitespace;
        }

        return result?.ToString() ?? value;
    }
}

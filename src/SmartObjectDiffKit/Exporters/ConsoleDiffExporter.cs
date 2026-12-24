using SmartObjectDiffKit.Infrastructure;
using System.Text;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to text formatted for a terminal, optionally with ANSI colors.
/// </summary>
public sealed class ConsoleDiffExporter : IDiffExporter
{
    private const string Reset = "\u001b[0m";
    private const string Red = "\u001b[31m";
    private const string Green = "\u001b[32m";
    private const string Yellow = "\u001b[33m";

    private readonly bool _useColors;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleDiffExporter"/> class that does not use colors.
    /// </summary>
    public ConsoleDiffExporter() : this(false)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleDiffExporter"/> class.
    /// </summary>
    /// <param name="useColors">Whether to color the output with ANSI escape sequences.</param>
    public ConsoleDiffExporter(bool useColors)
    {
        _useColors = useColors;
    }

    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        var sb = new StringBuilder();

        if (result.IsEqual)
        {
            AppendLine(sb, Green, "[OK] Objects are equal.");
            AppendTruncationNote(sb, result);
            return sb.ToString();
        }

        AppendLine(sb, null, $"[DIFF] Found {result.DifferenceCount} difference(s) in {ValueFormatter.FormatMilliseconds(result.ElapsedTime)}ms");
        sb.Append('-', 60).AppendLine();

        foreach (var diff in result.Differences)
        {
            var (icon, color) = diff.DifferenceType switch
            {
                DifferenceType.Added => ('+', Green),
                DifferenceType.Removed => ('-', Red),
                DifferenceType.Modified => ('~', Yellow),
                DifferenceType.TypeChanged => ('!', Yellow),
                DifferenceType.NullChanged => ('0', Yellow),
                DifferenceType.CollectionChanged => ('#', Yellow),
                DifferenceType.Moved => ('>', Yellow),
                _ => ('?', Yellow)
            };

            AppendLine(sb, color, $"  [{icon}] {ValueFormatter.EscapeControlCharacters(diff.PropertyPath)}");
            AppendLine(sb, Red, $"      Old: {FormatValue(diff.OldValue)}");
            AppendLine(sb, Green, $"      New: {FormatValue(diff.NewValue)}");
        }

        sb.Append('-', 60).AppendLine();
        AppendLine(sb, null, $"  Objects: {result.ComparedObjectCount} | Properties: {result.ComparedPropertyCount} | Depth: {result.MaximumDepth}");
        AppendTruncationNote(sb, result);

        return sb.ToString();
    }

    private void AppendTruncationNote(StringBuilder sb, DiffResult result)
    {
        if (result.IsTruncated)
            AppendLine(sb, Yellow, "  Truncated: a depth or difference limit was reached.");
    }

    private void AppendLine(StringBuilder sb, string? color, string text)
    {
        if (_useColors && color is not null)
            sb.Append(color).Append(text).AppendLine(Reset);
        else
            sb.AppendLine(text);
    }

    private static string FormatValue(object? value) =>
        ValueFormatter.EscapeControlCharacters(ValueFormatter.FormatOrNullText(value));
}

using SmartObjectDiffKit.Infrastructure;
using System.Text;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to plain text format.
/// </summary>
public sealed class PlainTextDiffExporter : IDiffExporter
{
    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        var sb = new StringBuilder();

        sb.AppendLine("=== Diff Report ===");
        sb.Append("Status: ").AppendLine(result.IsEqual ? "Equal" : "Different");
        if (result.IsTruncated)
            sb.AppendLine("Truncated: a depth or difference limit was reached");
        sb.Append("Differences: ").Append(result.DifferenceCount).AppendLine();
        sb.Append("Elapsed Time: ").Append(ValueFormatter.FormatMilliseconds(result.ElapsedTime)).AppendLine("ms");
        sb.Append("Objects Compared: ").Append(result.ComparedObjectCount).AppendLine();
        sb.Append("Properties Compared: ").Append(result.ComparedPropertyCount).AppendLine();
        sb.Append("Maximum Depth: ").Append(result.MaximumDepth).AppendLine();
        sb.AppendLine();

        if (result.Differences.Count > 0)
        {
            sb.AppendLine("--- Differences ---");
            foreach (var diff in result.Differences)
            {
                sb.Append("  [").Append(diff.DifferenceType).Append("] ").AppendLine(ValueFormatter.EscapeControlCharacters(diff.PropertyPath));
                sb.Append("    Old: ").AppendLine(FormatValue(diff.OldValue));
                sb.Append("    New: ").AppendLine(FormatValue(diff.NewValue));
                sb.Append("    Severity: ").Append(diff.Severity).Append(" | Depth: ").Append(diff.Depth).AppendLine();
                sb.AppendLine();
            }
        }

        sb.AppendLine("--- Statistics ---");
        sb.Append("  Visited Objects: ").Append(result.Statistics.VisitedObjects).AppendLine();
        sb.Append("  Compared Properties: ").Append(result.Statistics.ComparedProperties).AppendLine();
        sb.Append("  Compared Collections: ").Append(result.Statistics.ComparedCollections).AppendLine();
        sb.Append("  Maximum Depth Reached: ").Append(result.Statistics.MaximumDepthReached).AppendLine();

        return sb.ToString();
    }

    private static string FormatValue(object? value) =>
        ValueFormatter.EscapeControlCharacters(ValueFormatter.FormatOrNullText(value));
}

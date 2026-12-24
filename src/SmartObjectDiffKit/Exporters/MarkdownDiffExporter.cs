using SmartObjectDiffKit.Infrastructure;
using System.Text;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to Markdown format.
/// </summary>
public sealed class MarkdownDiffExporter : IDiffExporter
{
    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        var sb = new StringBuilder();

        // Two trailing spaces are a line break. Without them the summary renders as a single line.
        sb.AppendLine("# Diff Report");
        sb.AppendLine();
        sb.Append("**Status:** ").Append(result.IsEqual ? "Equal" : "Different").AppendLine("  ");
        if (result.IsTruncated)
            sb.AppendLine("**Truncated:** a depth or difference limit was reached  ");
        sb.Append("**Differences:** ").Append(result.DifferenceCount).AppendLine("  ");
        sb.Append("**Elapsed Time:** ").Append(ValueFormatter.FormatMilliseconds(result.ElapsedTime)).AppendLine("ms  ");
        sb.Append("**Objects Compared:** ").Append(result.ComparedObjectCount).AppendLine("  ");
        sb.Append("**Properties Compared:** ").Append(result.ComparedPropertyCount).AppendLine("  ");
        sb.Append("**Maximum Depth:** ").Append(result.MaximumDepth).AppendLine();
        sb.AppendLine();

        if (result.Differences.Count > 0)
        {
            sb.AppendLine("## Differences");
            sb.AppendLine();
            sb.AppendLine("| Property Path | Type | Old Value | New Value | Severity |");
            sb.AppendLine("|---|---|---|---|---|");

            foreach (var diff in result.Differences)
            {
                sb.Append("| ");
                AppendCode(sb, diff.PropertyPath);
                sb.Append(" | ").Append(diff.DifferenceType).Append(" | ");
                AppendText(sb, ValueFormatter.FormatOrNullText(diff.OldValue));
                sb.Append(" | ");
                AppendText(sb, ValueFormatter.FormatOrNullText(diff.NewValue));
                sb.Append(" | ").Append(diff.Severity).AppendLine(" |");
            }

            sb.AppendLine();
        }

        sb.AppendLine("## Statistics");
        sb.AppendLine();
        sb.Append("- Visited Objects: ").Append(result.Statistics.VisitedObjects).AppendLine();
        sb.Append("- Compared Properties: ").Append(result.Statistics.ComparedProperties).AppendLine();
        sb.Append("- Compared Collections: ").Append(result.Statistics.ComparedCollections).AppendLine();
        sb.Append("- Maximum Depth Reached: ").Append(result.Statistics.MaximumDepthReached).AppendLine();

        return sb.ToString();
    }

    /// <summary>
    /// Appends text that renders literally, so that a value cannot add HTML, links or images to the report.
    /// </summary>
    private static void AppendText(StringBuilder sb, string value)
    {
        foreach (var c in value)
        {
            switch (c)
            {
                case '\\' or '`' or '*' or '_' or '[' or ']' or '|' or '~':
                    sb.Append('\\').Append(c);
                    break;
                case '<': sb.Append("&lt;"); break;
                case '>': sb.Append("&gt;"); break;
                case '&': sb.Append("&amp;"); break;
                case '\n': sb.Append(' '); break;
                case '\r': break;
                default: sb.Append(c); break;
            }
        }
    }

    /// <summary>
    /// Appends a code span. Backslashes do not escape a backtick there, so the delimiter has to be longer than
    /// any run of backticks in the value.
    /// </summary>
    private static void AppendCode(StringBuilder sb, string value)
    {
        var longestRun = 0;
        var run = 0;
        foreach (var c in value)
        {
            run = c == '`' ? run + 1 : 0;
            longestRun = Math.Max(longestRun, run);
        }

        var padding = longestRun > 0 ? " " : "";
        sb.Append('`', longestRun + 1).Append(padding);
        sb.Append(value.Replace("|", "\\|").Replace("\r", "").Replace('\n', ' '));
        sb.Append(padding).Append('`', longestRun + 1);
    }
}

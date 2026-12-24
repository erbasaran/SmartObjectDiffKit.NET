using SmartObjectDiffKit.Infrastructure;
using System.Globalization;
using System.Text;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to CSV format.
/// </summary>
public sealed class CsvDiffExporter : IDiffExporter
{
    private static readonly char[] s_quotedCharacters = [',', '"', '\n', '\r'];

    private readonly bool _escapeFormulas;

    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDiffExporter"/> class that escapes formulas.
    /// </summary>
    public CsvDiffExporter() : this(true)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CsvDiffExporter"/> class.
    /// </summary>
    /// <param name="escapeFormulas">
    /// Whether to put an apostrophe before text that a spreadsheet would run as a formula. Turn this off only when
    /// the file is read by a program that needs the exact values and is never opened in a spreadsheet.
    /// </param>
    public CsvDiffExporter(bool escapeFormulas)
    {
        _escapeFormulas = escapeFormulas;
    }

    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        var sb = new StringBuilder();
        sb.AppendLine("PropertyPath,DifferenceType,OldValue,NewValue,OldType,NewType,Severity,Depth");

        foreach (var diff in result.Differences)
        {
            AppendField(sb, diff.PropertyPath);
            sb.Append(',').Append(diff.DifferenceType).Append(',');
            AppendField(sb, ValueFormatter.Format(diff.OldValue));
            sb.Append(',');
            AppendField(sb, ValueFormatter.Format(diff.NewValue));
            sb.Append(',');
            AppendField(sb, diff.OldType?.Name);
            sb.Append(',');
            AppendField(sb, diff.NewType?.Name);
            sb.Append(',').Append(diff.Severity).Append(',').Append(diff.Depth).AppendLine();
        }

        return sb.ToString();
    }

    private void AppendField(StringBuilder sb, string? value)
    {
        if (value == null)
        {
            sb.Append("\"\"");
            return;
        }

        if (_escapeFormulas && IsFormula(value))
            value = "'" + value;

        if (value.IndexOfAny(s_quotedCharacters) >= 0)
            sb.Append('"').Append(value.Replace("\"", "\"\"")).Append('"');
        else
            sb.Append(value);
    }

    // Numbers such as -5 start like a formula but are harmless.
    private static bool IsFormula(string value) =>
        value.Length > 0
        && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'
        && !double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _);
}

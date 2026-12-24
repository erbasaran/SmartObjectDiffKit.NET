using SmartObjectDiffKit.Infrastructure;
using System.Globalization;
using System.Text;
using System.Xml;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to XML format.
/// </summary>
public sealed class XmlDiffExporter : IDiffExporter
{
    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        using var output = new Utf8StringWriter();
        using (var writer = XmlWriter.Create(output, new XmlWriterSettings { Indent = true }))
            Write(writer, result);

        return output.ToString();
    }

    private static void Write(XmlWriter writer, DiffResult result)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("DiffResult");

        writer.WriteElementString("IsEqual", result.IsEqual.ToString());
        writer.WriteElementString("IsTruncated", result.IsTruncated.ToString());
        WriteNumber(writer, "DifferenceCount", result.DifferenceCount);
        writer.WriteElementString("ElapsedTimeMs", ValueFormatter.FormatMilliseconds(result.ElapsedTime));
        WriteNumber(writer, "ComparedObjectCount", result.ComparedObjectCount);
        WriteNumber(writer, "ComparedPropertyCount", result.ComparedPropertyCount);
        WriteNumber(writer, "MaximumDepth", result.MaximumDepth);

        writer.WriteStartElement("Differences");
        foreach (var diff in result.Differences)
        {
            writer.WriteStartElement("Difference");
            WriteText(writer, "PropertyPath", diff.PropertyPath);
            WriteText(writer, "OldValue", ValueFormatter.Format(diff.OldValue));
            WriteText(writer, "NewValue", ValueFormatter.Format(diff.NewValue));
            WriteText(writer, "OldType", diff.OldType?.Name);
            WriteText(writer, "NewType", diff.NewType?.Name);
            writer.WriteElementString("DifferenceType", diff.DifferenceType.ToString());
            writer.WriteElementString("Severity", diff.Severity.ToString());
            WriteNumber(writer, "Depth", diff.Depth);
            writer.WriteEndElement();
        }

        writer.WriteEndElement();

        writer.WriteStartElement("Statistics");
        WriteNumber(writer, "VisitedObjects", result.Statistics.VisitedObjects);
        WriteNumber(writer, "ComparedProperties", result.Statistics.ComparedProperties);
        WriteNumber(writer, "ComparedCollections", result.Statistics.ComparedCollections);
        WriteNumber(writer, "MaximumDepthReached", result.Statistics.MaximumDepthReached);
        writer.WriteEndElement();

        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteNumber(XmlWriter writer, string name, int value) =>
        writer.WriteElementString(name, value.ToString(CultureInfo.InvariantCulture));

    private static void WriteText(XmlWriter writer, string name, string? value) =>
        writer.WriteElementString(name, value is null ? null : ReplaceInvalidCharacters(value));

    /// <summary>
    /// Replaces characters that XML cannot represent, not even escaped, with U+FFFD.
    /// </summary>
    private static string ReplaceInvalidCharacters(string value)
    {
        StringBuilder? result = null;

        for (var i = 0; i < value.Length; i++)
        {
            if (XmlConvert.IsXmlChar(value[i]))
                continue;

            if (i + 1 < value.Length && XmlConvert.IsXmlSurrogatePair(value[i + 1], value[i]))
            {
                i++;
                continue;
            }

            result ??= new StringBuilder(value);
            result[i] = '\uFFFD';
        }

        return result?.ToString() ?? value;
    }

    // XmlWriter declares the encoding of its output. A plain StringWriter reports UTF-16, which
    // makes the document unreadable once it is saved as UTF-8.
    private sealed class Utf8StringWriter() : StringWriter(CultureInfo.InvariantCulture)
    {
        public override Encoding Encoding => Encoding.UTF8;
    }
}

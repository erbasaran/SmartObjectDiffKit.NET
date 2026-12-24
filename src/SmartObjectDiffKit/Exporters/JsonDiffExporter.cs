using SmartObjectDiffKit.Infrastructure;
using System.Text;
using System.Text.Json;

namespace SmartObjectDiffKit.Exporters;

/// <summary>
/// Exports diff results to JSON format.
/// </summary>
public sealed class JsonDiffExporter : IDiffExporter
{
    private const int FlushThreshold = 16 * 1024;

    private readonly bool _indented;

    /// <summary>
    /// Initializes a new instance of the <see cref="JsonDiffExporter"/> class.
    /// </summary>
    /// <param name="indented">Whether to indent the output.</param>
    public JsonDiffExporter(bool indented = true)
    {
        _indented = indented;
    }

    /// <inheritdoc/>
    public string Export(DiffResult result)
    {
        if (result == null) throw new ArgumentNullException(nameof(result));

        // A difference takes about 300 bytes, so most documents fit without growing the buffer.
        using var stream = new MemoryStream(512 + Math.Min(result.DifferenceCount, 10_000) * 300);
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = _indented }))
            Write(writer, result);

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private static void Write(Utf8JsonWriter writer, DiffResult result)
    {
        writer.WriteStartObject();
        writer.WriteBoolean("isEqual", result.IsEqual);
        writer.WriteBoolean("isTruncated", result.IsTruncated);
        writer.WriteNumber("differenceCount", result.DifferenceCount);
        writer.WriteNumber("elapsedTime", result.ElapsedTime.TotalMilliseconds);
        writer.WriteNumber("comparedObjectCount", result.ComparedObjectCount);
        writer.WriteNumber("comparedPropertyCount", result.ComparedPropertyCount);
        writer.WriteNumber("maximumDepth", result.MaximumDepth);

        writer.WriteStartArray("differences");
        foreach (var diff in result.Differences)
        {
            writer.WriteStartObject();
            writer.WriteString("propertyPath", diff.PropertyPath);
            writer.WriteString("oldValue", ValueFormatter.Format(diff.OldValue));
            writer.WriteString("newValue", ValueFormatter.Format(diff.NewValue));
            writer.WriteString("oldType", diff.OldType?.Name);
            writer.WriteString("newType", diff.NewType?.Name);
            writer.WriteString("differenceType", diff.DifferenceType.ToString());
            writer.WriteString("severity", diff.Severity.ToString());
            writer.WriteNumber("depth", diff.Depth);
            writer.WriteEndObject();

            // Otherwise the writer buffers the whole document before copying it to the stream.
            if (writer.BytesPending > FlushThreshold)
                writer.Flush();
        }

        writer.WriteEndArray();

        writer.WriteStartObject("statistics");
        writer.WriteNumber("visitedObjects", result.Statistics.VisitedObjects);
        writer.WriteNumber("comparedProperties", result.Statistics.ComparedProperties);
        writer.WriteNumber("comparedCollections", result.Statistics.ComparedCollections);
        writer.WriteNumber("maximumDepthReached", result.Statistics.MaximumDepthReached);
        writer.WriteEndObject();

        writer.WriteEndObject();
    }
}

using AwesomeAssertions;
using SmartObjectDiffKit.Exporters;
using SmartObjectDiffKit.UnitTests.TestModels;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace SmartObjectDiffKit.UnitTests;

public class ExporterTests
{
    private readonly DiffResult _testResult;

    public ExporterTests()
    {
        var a = new SimpleObject { Id = 1, Name = "Old", Price = 9.99m };
        var b = new SimpleObject { Id = 1, Name = "New", Price = 19.99m };
        _testResult = ObjectDiffer.Create().Compare(a, b);
    }

    [Fact]
    public void JsonExporter_ProducesValidJson()
    {
        var json = _testResult.ToJson();
        json.Should().Contain("\"differenceCount\"");
        json.Should().Contain("\"differences\"");
        json.Should().Contain("Name");
    }

    [Fact]
    public void XmlExporter_ProducesValidXml()
    {
        var xml = _testResult.ToXml();
        xml.Should().Contain("<DiffResult>");
        xml.Should().Contain("<Differences>");
        xml.Should().Contain("<Difference>");
    }

    [Fact]
    public void MarkdownExporter_ProducesMarkdown()
    {
        var md = _testResult.ToMarkdown();
        md.Should().Contain("# Diff Report");
        md.Should().Contain("## Differences");
        md.Should().Contain("| Property Path |");
    }

    [Fact]
    public void HtmlExporter_ProducesHtml()
    {
        var html = _testResult.ToHtml();
        html.Should().Contain("<!DOCTYPE html>");
        html.Should().Contain("<table>");
        html.Should().Contain("Diff Report");
    }

    [Fact]
    public void CsvExporter_ProducesCsv()
    {
        var csv = _testResult.ToCsv();
        csv.Should().Contain("PropertyPath,DifferenceType");
        csv.Should().Contain("Name");
    }

    [Fact]
    public void PlainTextExporter_ProducesText()
    {
        var text = _testResult.ToPlainText();
        text.Should().Contain("=== Diff Report ===");
        text.Should().Contain("--- Differences ---");
    }

    [Fact]
    public void ConsoleExporter_ProducesConsoleOutput()
    {
        var output = _testResult.ToConsole();
        output.Should().Contain("[DIFF]");
    }

    [Fact]
    public void EqualResult_JsonExporter_ShowsEqual()
    {
        var a = new SimpleObject { Id = 1, Name = "Test" };
        var b = new SimpleObject { Id = 1, Name = "Test" };
        var result = ObjectDiffer.Create().Compare(a, b);

        var json = result.ToJson();
        json.Should().Contain("\"isEqual\": true");
    }

    [Fact]
    public void Export_WithCustomExporter_Works()
    {
        var exporter = new PlainTextDiffExporter();
        var output = _testResult.Export(exporter);
        output.Should().Contain("=== Diff Report ===");
    }

    [Fact]
    public void AllExporters_DoNotDependOnCurrentCulture()
    {
        var result = new DiffResult(
            ObjectDiffer.Create().Compare(1.5m, 2.5m).Differences, TimeSpan.FromMilliseconds(1.25), 1, 0, 0, new DiffStatistics(1, 0, 0, 0, 0));
        var previous = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            foreach (var output in new[] { result.ToJson(), result.ToXml(), result.ToCsv(), result.ToHtml(), result.ToMarkdown(), result.ToPlainText(), result.ToConsole() })
            {
                output.Should().Contain("1.5").And.NotContain("1,5").And.NotContain("1,25");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void AllExporters_KeepFullDateTimePrecision()
    {
        var date = new DateTime(2024, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        var result = ObjectDiffer.Create().Compare(date, date.AddTicks(1));

        result.ToJson().Should().Contain("2024-01-02T03:04:05.0000000Z").And.Contain("2024-01-02T03:04:05.0000001Z");
    }

    [Fact]
    public void JsonExporter_RoundTripsSpecialCharacters()
    {
        const string Value = "\"quoted\" \\ \n ğüşİ <b>";
        using var json = JsonDocument.Parse(ObjectDiffer.Create().Compare(null, Value).ToJson(indented: false));

        var difference = json.RootElement.GetProperty("differences")[0];
        difference.GetProperty("newValue").GetString().Should().Be(Value);
        difference.GetProperty("oldValue").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public void XmlExporter_ProducesDocumentThatLoadsAsUtf8()
    {
        var xml = ObjectDiffer.Create().Compare("a\0b\uD800", "ğ😀").ToXml();

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml));
        var difference = XDocument.Load(stream).Descendants("Difference").Single();
        difference.Element("OldValue")!.Value.Should().Be("a\uFFFDb\uFFFD");
        difference.Element("NewValue")!.Value.Should().Be("ğ😀");
    }

    [Theory]
    [InlineData("=HYPERLINK(\"http://x\")", "\"'=HYPERLINK(\"\"http://x\"\")\"")]
    [InlineData("@SUM(1)", "'@SUM(1)")]
    [InlineData("-1+1", "'-1+1")]
    [InlineData("-12.5", "-12.5")]
    [InlineData("a,b", "\"a,b\"")]
    public void CsvExporter_EscapesFormulas(string value, string expected)
    {
        ObjectDiffer.Create().Compare("old", value).ToCsv().Should().Contain($",old,{expected},");
    }

    [Fact]
    public void CsvExporter_FormulaEscapingCanBeTurnedOff()
    {
        ObjectDiffer.Create().Compare("old", "=1").Export(new CsvDiffExporter(escapeFormulas: false)).Should().Contain(",old,=1,");
    }

    [Fact]
    public void MarkdownExporter_EscapesMarkup()
    {
        var a = new Dictionary<string, string> { ["a|`b"] = "x" };
        var b = new Dictionary<string, string> { ["a|`b"] = "<script>|[x](y)\\" };

        ObjectDiffer.Create().Compare(a, b).ToMarkdown()
            .Should().Contain("| `` [\"a\\|`b\"] `` | Modified | x | &lt;script&gt;\\|\\[x\\](y)\\\\ | Medium |");
    }

    [Fact]
    public void HtmlExporter_EncodesValuesAndDeclaresCharset()
    {
        ObjectDiffer.Create().Compare("a", "<script>").ToHtml()
            .Should().Contain("<meta charset=\"utf-8\">").And.Contain("&lt;script&gt;").And.NotContain("<script>");
    }

    [Fact]
    public void TextExporters_NeutralizeControlCharacters()
    {
        var result = ObjectDiffer.Create().Compare("a", "\u001b[2J\r\nforged");

        result.ToConsole().Should().Contain(@"New: \u001B[2J\r\nforged").And.NotContain("\u001b");
        result.ToPlainText().Should().Contain(@"New: \u001B[2J\r\nforged").And.NotContain("\u001b");
    }

    [Fact]
    public void ConsoleExporter_ColorsAreOptional()
    {
        _testResult.ToConsole().Should().NotContain("\u001b[");
        _testResult.ToConsole(useColors: true).Should().Contain("\u001b[33m").And.Contain("\u001b[0m");
    }

    [Fact]
    public void AllExporters_MentionTruncation()
    {
        var result = ObjectDiffer.Create().MaxDifferences(1).Compare(new[] { 1, 2 }, new[] { 3, 4 });

        result.ToJson().Should().Contain("\"isTruncated\": true");
        result.ToXml().Should().Contain("<IsTruncated>True</IsTruncated>");
        foreach (var output in new[] { result.ToHtml(), result.ToMarkdown(), result.ToPlainText(), result.ToConsole() })
            output.Should().Contain("Truncated");
    }
}

using AwesomeAssertions;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SmartObjectDiffKit.UnitTests;

public class JsonComparisonTests
{
    [Fact]
    public void Compare_JsonElements_ReportsEveryKindOfDifference()
    {
        var result = ObjectDiffer.Create().Compare(
            Parse("""{"same":1,"name":"a","nested":{"items":[1,2]},"gone":true,"kind":"1","empty":null}"""),
            Parse("""{"same":1.0,"name":"b","nested":{"items":[1,3,4]},"new":true,"kind":1,"empty":"x"}"""));

        result.Differences.Select(d => (d.PropertyPath, d.DifferenceType)).Should().BeEquivalentTo(new[]
        {
            ("name", DifferenceType.Modified),
            ("nested.items[1]", DifferenceType.Modified),
            ("nested.items[2]", DifferenceType.Added),
            ("gone", DifferenceType.Removed),
            ("kind", DifferenceType.TypeChanged),
            ("empty", DifferenceType.NullChanged),
            ("new", DifferenceType.Added)
        });
    }

    [Fact]
    public void Compare_JsonNodes_ComparesContent()
    {
        ObjectDiffer.Create().Compare(JsonNode.Parse("""{"a":[1,"x"]}"""), JsonNode.Parse("""{"a":[1,"x"]}""")).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(JsonNode.Parse("""{"a":[1,"x"]}"""), JsonNode.Parse("""{"a":[1,"y"]}"""))
            .Differences.Should().ContainSingle(d => d.PropertyPath == "a[1]");
    }

    [Fact]
    public void Compare_JsonValuesWithDifferentBacking_ComparesContent()
    {
        ObjectDiffer.Create().Compare(JsonValue.Create(5), JsonNode.Parse("5")).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(JsonValue.Create(5L), JsonNode.Parse("6")).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_Json_HonorsOptions()
    {
        ObjectDiffer.Create().CaseInsensitive().IgnoreProperty("time").IgnoreCollectionOrder().Compare(
            Parse("""{"name":"A","time":1,"items":[{"id":1,"time":1},{"id":2}]}"""),
            Parse("""{"items":[{"id":2.0},{"time":2,"id":1}],"time":2,"name":"a"}""")).IsEqual.Should().BeTrue();

        ObjectDiffer.Create().IgnoreNullValues().Compare(
            Parse("""{"a":null,"b":1}"""), Parse("""{"a":1,"b":1,"c":null}""")).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_JsonInsideObject_ExtendsPath()
    {
        ObjectDiffer.Create().Compare(new { Data = Parse("""{"x":1}""") }, new { Data = Parse("""{"x":2}""") })
            .Differences.Should().ContainSingle(d => d.PropertyPath == "Data.x");
    }

    private static JsonElement Parse(string json) => JsonSerializer.Deserialize<JsonElement>(json);
}

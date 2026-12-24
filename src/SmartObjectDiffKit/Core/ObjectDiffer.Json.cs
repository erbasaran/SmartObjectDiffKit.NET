using System.Text.Json;
using System.Text.Json.Nodes;

namespace SmartObjectDiffKit;

public sealed partial class ObjectDiffer
{
    private void CompareJson(JsonElement expected, JsonElement actual, int depth, ComparisonContext context)
    {
        var isExpectedNull = IsJsonNull(expected);
        var isActualNull = IsJsonNull(actual);

        if (isExpectedNull || isActualNull)
        {
            if (isExpectedNull != isActualNull)
            {
                AddDifference(
                    context, isExpectedNull ? null : expected, isActualNull ? null : actual, DifferenceType.NullChanged, depth);
            }

            return;
        }

        if (GetJsonKind(expected) != GetJsonKind(actual))
        {
            context.AddDifference(expected, actual, DifferenceType.TypeChanged, DifferenceSeverity.High, depth);
            return;
        }

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                CompareJsonObjects(expected, actual, depth, context);
                break;

            case JsonValueKind.Array:
                context.CountCollection();
                if (_options.IgnoreCollectionOrder)
                    CompareUnordered(GetJsonItems(expected), GetJsonItems(actual), depth, context);
                else
                    CompareOrdered(GetJsonItems(expected), GetJsonItems(actual), null, depth, context);
                break;

            default:
                var areEqual = expected.ValueKind == JsonValueKind.String
                    ? AreStringsEqual(expected.GetString()!, actual.GetString()!)
                    : JsonElement.DeepEquals(expected, actual);

                if (!areEqual)
                    AddDifference(context, expected, actual, DifferenceType.Modified, depth);
                break;
        }
    }

    private void CompareJsonObjects(JsonElement expected, JsonElement actual, int depth, ComparisonContext context)
    {
        var expectedMembers = GetJsonMembers(expected);
        var actualMembers = GetJsonMembers(actual);
        var memberDepth = depth + 1;
        var pathLength = context.Path.Length;

        foreach (var member in expectedMembers)
        {
            var isMatched = actualMembers.TryGetValue(member.Key, out var actualValue);
            if (_ignoreNullOrDefault && (IsJsonNull(member.Value) || (isMatched && IsJsonNull(actualValue))))
                continue;

            AppendMember(context.Path, member.Key);

            if (isMatched)
            {
                context.CountProperty();
                CompareValues(member.Value, actualValue, memberDepth, context);
            }
            else
            {
                AddDifference(context, member.Value, null, DifferenceType.Removed, memberDepth);
            }

            context.Path.Length = pathLength;

            if (context.IsStopped)
                return;
        }

        foreach (var member in actualMembers)
        {
            if (expectedMembers.ContainsKey(member.Key) || (_ignoreNullOrDefault && IsJsonNull(member.Value)))
                continue;

            AppendMember(context.Path, member.Key);
            AddDifference(context, null, member.Value, DifferenceType.Added, memberDepth);
            context.Path.Length = pathLength;

            if (context.IsStopped)
                return;
        }
    }

    private int GetJsonMatchHash(JsonElement element, int depth)
    {
        var kind = (int)GetJsonKind(element);

        switch (element.ValueKind)
        {
            case JsonValueKind.Null or JsonValueKind.Undefined:
                return 0;

            case JsonValueKind.String:
                return GetStringHashCode(element.GetString()!);

            case JsonValueKind.Number:
                return element.TryGetDouble(out var number) ? number.GetHashCode() : kind;

            case JsonValueKind.Object when !_ignoreNullOrDefault && !_hasCustomComparers && depth < _options.MaxDepth:
                // Members can appear in any order, so their hashes are added up.
                var hash = kind;
                foreach (var member in GetJsonMembers(element))
                {
                    hash = unchecked(hash + CombineHashCodes(
                        StringComparer.Ordinal.GetHashCode(member.Key), GetJsonMatchHash(member.Value, depth + 1)));
                }

                return hash;

            default:
                return kind;
        }
    }

    // When a name is repeated the last value wins, as it does in System.Text.Json.
    private Dictionary<string, JsonElement> GetJsonMembers(JsonElement element)
    {
        var members = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if (!_options.ShouldIgnoreMember(property.Name, typeof(JsonElement)))
                members[property.Name] = property.Value;
        }

        return members;
    }

    private static List<object?> GetJsonItems(JsonElement element)
    {
        var items = new List<object?>(element.GetArrayLength());
        foreach (var item in element.EnumerateArray())
            items.Add(item);

        return items;
    }

    private static JsonElement ToJsonElement(object value)
    {
        if (value is JsonElement element)
            return element;

        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            ((JsonNode)value).WriteTo(writer);

        // 1000 is the deepest nesting Utf8JsonWriter produces.
        var json = new ReadOnlySpan<byte>(stream.GetBuffer(), 0, (int)stream.Length);
        var reader = new Utf8JsonReader(json, new JsonReaderOptions { MaxDepth = 1000 });
        return JsonElement.ParseValue(ref reader);
    }

    private static JsonValueKind GetJsonKind(JsonElement element) =>
        element.ValueKind == JsonValueKind.False ? JsonValueKind.True : element.ValueKind;

    private static bool IsJsonNull(JsonElement element) => element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
}

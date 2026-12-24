using AwesomeAssertions;
using SmartObjectDiffKit.UnitTests.TestModels;
using System.Collections;
using System.Collections.Immutable;
using System.Dynamic;

namespace SmartObjectDiffKit.UnitTests;

public class CollectionComparisonTests
{
    [Fact]
    public void Compare_EqualLists_ReturnsNoDifferences()
    {
        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 1, 2, 3 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_DifferentLists_DetectsChanges()
    {
        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 1, 2, 4 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_ListWithExtraItems_DetectsAdded()
    {
        var a = new List<int> { 1, 2 };
        var b = new List<int> { 1, 2, 3 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Added);
    }

    [Fact]
    public void Compare_ListWithMissingItems_DetectsRemoved()
    {
        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 1, 2 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Removed);
    }

    [Fact]
    public void Compare_Arrays_EqualArrays_ReturnsNoDifferences()
    {
        var a = new[] { 1, 2, 3 };
        var b = new[] { 1, 2, 3 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_Arrays_DifferentArrays_DetectsChanges()
    {
        var a = new[] { 1, 2, 3 };
        var b = new[] { 1, 2, 4 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_EqualDictionaries_ReturnsNoDifferences()
    {
        var a = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };
        var b = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_DifferentDictionaries_DetectsChanges()
    {
        var a = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };
        var b = new Dictionary<string, int> { { "a", 1 }, { "b", 3 } };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_DictionaryWithExtraKey_DetectsAdded()
    {
        var a = new Dictionary<string, int> { { "a", 1 } };
        var b = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Added);
    }

    [Fact]
    public void Compare_DictionaryWithMissingKey_DetectsRemoved()
    {
        var a = new Dictionary<string, int> { { "a", 1 }, { "b", 2 } };
        var b = new Dictionary<string, int> { { "a", 1 } };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Removed);
    }

    [Fact]
    public void Compare_IgnoreCollectionOrder_SameItemsDifferentOrder_ReturnsEqual()
    {
        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 3, 1, 2 };

        var result = ObjectDiffer.Create().IgnoreCollectionOrder().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_OrderSensitive_DifferentOrder_ReturnsNotEqual()
    {
        var a = new List<int> { 1, 2, 3 };
        var b = new List<int> { 3, 1, 2 };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_EmptyLists_ReturnsEqual()
    {
        var a = new List<int>();
        var b = new List<int>();

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_HashSets_EqualSets_ReturnsEqual()
    {
        var a = new HashSet<string> { "a", "b", "c" };
        var b = new HashSet<string> { "a", "b", "c" };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_KeyedCollections_MatchesByKey()
    {
        var a = new List<KeyedItem>
        {
            new() { Id = "key1", Value = "Original" },
            new() { Id = "key2", Value = "Unchanged" }
        };
        var b = new List<KeyedItem>
        {
            new() { Id = "key2", Value = "Unchanged" },
            new() { Id = "key1", Value = "Modified" }
        };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.DifferenceCount.Should().Be(1);
        result.Differences[0].PropertyPath.Should().Be("[\"key1\"].Value");
        result.Differences[0].OldValue.Should().Be("Original");
        result.Differences[0].NewValue.Should().Be("Modified");
    }

    [Fact]
    public void Compare_KeyedCollections_DetectsAddedAndRemovedByKey()
    {
        var a = new List<KeyedItem>
        {
            new() { Id = "key1", Value = "Val" }
        };
        var b = new List<KeyedItem>
        {
            new() { Id = "key2", Value = "Val" }
        };

        var result = ObjectDiffer.Create().Compare(a, b);
        result.IsEqual.Should().BeFalse();
        result.DifferenceCount.Should().Be(2);
        result.Differences.Should().Contain(d => d.DifferenceType == DifferenceType.Removed && d.PropertyPath == "[\"key1\"]");
        result.Differences.Should().Contain(d => d.DifferenceType == DifferenceType.Added && d.PropertyPath == "[\"key2\"]");
    }

    [Fact]
    public void Compare_UnorderedComplexObjects_MatchesStructurally()
    {
        var a = new List<OrderItem>
        {
            new() { Name = "Widget", Quantity = 5 },
            new() { Name = "Gadget", Quantity = 2 }
        };
        var b = new List<OrderItem>
        {
            new() { Name = "Gadget", Quantity = 2 },
            new() { Name = "Widget", Quantity = 5 }
        };

        var result = ObjectDiffer.Create().IgnoreCollectionOrder().Compare(a, b);
        result.IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_NonGenericCollections_ComparesContent()
    {
        ObjectDiffer.Create().Compare(new ArrayList { 1, "a" }, new ArrayList { 1, "b" })
            .Differences.Should().ContainSingle(d => d.PropertyPath == "[1]");
        ObjectDiffer.Create().Compare(new Hashtable { ["k"] = 1 }, new Hashtable { ["k"] = 2 })
            .Differences.Should().ContainSingle(d => d.PropertyPath == "[\"k\"]");
    }

    [Fact]
    public void Compare_Sets_IgnoresInsertionOrder()
    {
        ObjectDiffer.Create().Compare(new HashSet<int> { 1, 2 }, new HashSet<int> { 2, 1 }).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(new HashSet<int> { 1, 2 }, new HashSet<int> { 2, 3 })
            .Differences.Select(d => (d.DifferenceType, d.OldValue ?? d.NewValue))
            .Should().Equal((DifferenceType.Removed, 1), (DifferenceType.Added, 3));
    }

    [Fact]
    public void Compare_ByteArrays_ReportsOnlyDifferingElements()
    {
        var a = new byte[1000];
        var b = new byte[1002];
        b[0] = 1;
        b[999] = 2;

        var result = ObjectDiffer.Create().Compare(a, b);

        result.Differences.Select(d => d.PropertyPath).Should().Equal("[0]", "[999]", "[1000]", "[1001]");
        result.ComparedObjectCount.Should().Be(1001);
    }

    [Fact]
    public void Compare_MultidimensionalArrays_ComparesShapeAndContent()
    {
        ObjectDiffer.Create().Compare(new int[2, 3], new int[2, 3]).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(new int[2, 3], new int[3, 2])
            .Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.CollectionChanged);
        ObjectDiffer.Create().Compare(new[,] { { 1, 2 } }, new[,] { { 1, 3 } }).DifferenceCount.Should().Be(1);
    }

    [Fact]
    public void Compare_ImmutableArrays_HandlesDefaultInstance()
    {
        var items = ImmutableArray.Create(1);

        ObjectDiffer.Create().Compare(items, ImmutableArray.Create(1)).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(default(ImmutableArray<int>), ImmutableArray<int>.Empty).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(default(ImmutableArray<int>), items)
            .Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Added);
    }

    [Fact]
    public void Compare_Memory_ComparesContent()
    {
        ObjectDiffer.Create().Compare(new { Data = new Memory<int>([1, 2]) }, new { Data = new Memory<int>([1, 2]) }).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(new { Data = new Memory<int>([1, 2]) }, new { Data = new Memory<int>([1, 3]) })
            .Differences.Should().ContainSingle(d => d.PropertyPath == "Data[1]");
    }

    [Fact]
    public void Compare_TypeThatOnlyLooksLikeCollection_UsesEquals()
    {
        ObjectDiffer.Create().Compare(new ScalarToken(1), new ScalarToken(1)).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(new ScalarToken(1), new ScalarToken(2)).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_DictionaryWithoutNonGenericInterface_ComparesEntries()
    {
        IDictionary<string, object?> a = new ExpandoObject();
        IDictionary<string, object?> b = new ExpandoObject();
        a["x"] = 1;
        b["x"] = 2;

        ObjectDiffer.Create().Compare(a, b).Differences.Should().ContainSingle(d => d.PropertyPath == "[\"x\"]");
    }

    [Fact]
    public void Compare_DictionariesSharingKeyComparer_UsesIt()
    {
        var a = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["A"] = 1 };
        var b = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 1 };

        ObjectDiffer.Create().Compare(a, b).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_DictionariesWithDifferentKeyComparers_DetectsExtraKeys()
    {
        var a = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { ["a"] = 1 };
        var b = new Dictionary<string, int> { ["a"] = 1, ["A"] = 2 };

        ObjectDiffer.Create().Compare(a, b).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Added);
        ObjectDiffer.Create().Compare(b, a).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Removed);
    }

    [Fact]
    public void Compare_DictionaryEntryWithNullValue_IsNotMissing()
    {
        var a = new Dictionary<string, string?> { ["a"] = null };

        ObjectDiffer.Create().Compare(a, new Dictionary<string, string?> { ["a"] = null }).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(a, new Dictionary<string, string?>())
            .Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Removed);
    }

    [Fact]
    public void Compare_KeyedCollections_WithRepeatedKeys_DetectsCountDifference()
    {
        List<KeyedItem> one = [new() { Id = "k", Value = "a" }];
        List<KeyedItem> two = [new() { Id = "k", Value = "a" }, new() { Id = "k", Value = "b" }];

        ObjectDiffer.Create().Compare(two, one).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Removed);
        ObjectDiffer.Create().Compare(one, two).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Added);
        ObjectDiffer.Create().Compare(two, two.ToList()).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_KeyedCollections_WithNullItemsAndKeys_MatchesThem()
    {
        static List<KeyedItem?> Create(string value) => [null, new() { Id = null!, Value = value }];

        ObjectDiffer.Create().Compare(Create("a"), Create("a")).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(Create("a"), Create("b")).Differences.Should().ContainSingle(d => d.PropertyPath == "[1].Value");
    }

    [Fact]
    public void Compare_KeyedCollections_WithoutKey_ReportsIndex()
    {
        List<KeyedItem?> unkeyed = [new() { Id = "k" }, null, new() { Id = null! }];
        List<KeyedItem?> keyed = [new() { Id = "k" }];

        ObjectDiffer.Create().Compare(unkeyed, keyed).Differences.Select(d => (d.DifferenceType, d.PropertyPath))
            .Should().Equal((DifferenceType.Removed, "[1]"), (DifferenceType.Removed, "[2]"));
        ObjectDiffer.Create().Compare(keyed, unkeyed).Differences.Select(d => (d.DifferenceType, d.PropertyPath))
            .Should().Equal((DifferenceType.Added, "[1]"), (DifferenceType.Added, "[2]"));
    }

    [Fact]
    public void Compare_KeyedCollections_CaseInsensitive_MatchesKeysTheSameWay()
    {
        List<KeyedItem> a = [new() { Id = "KEY", Value = "a" }];
        List<KeyedItem> b = [new() { Id = "key", Value = "A" }];

        ObjectDiffer.Create().CaseInsensitive().Compare(a, b).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_IgnoreCollectionOrder_RespectsMultiplicity()
    {
        ObjectDiffer.Create().IgnoreCollectionOrder()
            .Compare(new List<int> { 1, 1, 2 }, new List<int> { 1, 2, 2 }).DifferenceCount.Should().Be(2);
    }

    [Fact]
    public void Compare_IgnoreCollectionOrder_AppliesStringOptionsAndNestedOrder()
    {
        var a = new List<Order> { new() { Product = " A ", Items = [new() { Name = "x" }, new() { Name = "y" }] }, new() { Product = "b" } };
        var b = new List<Order> { new() { Product = "B" }, new() { Product = "a", Items = [new() { Name = "Y" }, new() { Name = "X" }] } };

        ObjectDiffer.Create().IgnoreCollectionOrder().CaseInsensitive().TrimStrings().Compare(a, b).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_IgnoreCollectionOrder_LargeCollection_DoesNotCompareEveryPair()
    {
        var a = Enumerable.Range(0, 20_000).Select(i => new SimpleObject { Id = i, Name = "n" + i }).ToList();
        var b = Enumerable.Range(0, 20_000).Reverse().Select(i => new SimpleObject { Id = i, Name = "n" + i }).ToList();

        var result = ObjectDiffer.Create().IgnoreCollectionOrder().Compare(a, b);

        result.IsEqual.Should().BeTrue();
        result.ElapsedTime.Should().BeLessThan(TimeSpan.FromSeconds(5), "comparing all 400 million pairs takes far longer");
    }

    private sealed class ScalarToken(int value) : IEnumerable<ScalarToken>
    {
        private readonly int _value = value;

        public IEnumerator<ScalarToken> GetEnumerator() => Enumerable.Empty<ScalarToken>().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override bool Equals(object? obj) => obj is ScalarToken other && other._value == _value;
        public override int GetHashCode() => _value;
    }
}

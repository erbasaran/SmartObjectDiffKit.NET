using AwesomeAssertions;
using SmartObjectDiffKit.UnitTests.TestModels;

namespace SmartObjectDiffKit.UnitTests;

public class GraphComparisonTests
{
    [Fact]
    public void Compare_ReferenceSharedOnOneSideOnly_ComparesEveryOccurrence()
    {
        var shared = new Address { City = "Springfield" };
        var a = new Shipment { Billing = shared, Delivery = shared };
        var b = new Shipment { Billing = new Address { City = "Springfield" }, Delivery = new Address { City = "Shelbyville" } };

        ObjectDiffer.Create().Compare(a, b).Differences.Should().ContainSingle(d => d.PropertyPath == "Delivery.City");
        ObjectDiffer.Create().Compare(b, a).Differences.Should().ContainSingle(d => d.PropertyPath == "Delivery.City");
    }

    [Fact]
    public void Compare_ReferenceSharedOnBothSides_ReportsEveryPath()
    {
        static List<Node> Create(string leafName)
        {
            var leaf = new Node(leafName);
            var parent = new Node("parent") { Children = { leaf } };
            return [parent, parent, leaf];
        }

        var result = ObjectDiffer.Create().Compare(Create("old"), Create("new"));

        result.Differences.Select(d => (d.PropertyPath, d.Depth)).Should().Equal(
            ("[0].Children[0].Name", 4), ("[1].Children[0].Name", 4), ("[2].Name", 2));
    }

    [Fact]
    public void Compare_DifferenceInsideCycle_IsReportedOnce()
    {
        var result = ObjectDiffer.Create().Compare(CreateRing("a", "b", "c"), CreateRing("a", "b", "x"));

        result.Differences.Should().ContainSingle()
            .Which.PropertyPath.Should().Be("Children[0].Children[0].Name");
        result.IsTruncated.Should().BeFalse();
    }

    [Fact]
    public void Compare_CycleWithIgnoredOrder_Terminates()
    {
        ObjectDiffer.Create().IgnoreCollectionOrder()
            .Compare(CreateRing("a", "b", "c"), CreateRing("a", "b", "c")).IsEqual.Should().BeTrue();

        ObjectDiffer.Create().IgnoreCollectionOrder()
            .Compare(CreateRing("a", "b", "c"), CreateRing("a", "b", "x")).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_CollectionContainingItself_Terminates()
    {
        static List<object> Create(int value)
        {
            var list = new List<object> { value };
            list.Insert(0, list);
            list.Insert(0, list);
            return list;
        }

        ObjectDiffer.Create().Compare(Create(1), Create(1)).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(Create(1), Create(2)).Differences.Should().ContainSingle(d => d.PropertyPath == "[2]");
    }

    [Fact]
    public void Compare_FailedUnorderedMatch_DoesNotAffectLaterResults()
    {
        // While "first" is tested against the wrong candidate, "shared" is found equal to its counterpart only
        // because that candidate is assumed to match. The assumption fails, so the result must be discarded.
        static Node Create(string deepName)
        {
            var first = new Node("item");
            var shared = new Node("shared") { Children = { first } };
            first.Children.Add(shared);
            first.Children.Add(new Node(deepName));
            return new Node("root") { Children = { first, shared } };
        }

        // "shared" contains "first", so neither of them has a match.
        ObjectDiffer.Create().IgnoreCollectionOrder().Compare(Create("x"), Create("y"))
            .Differences.Select(d => (d.DifferenceType, d.PropertyPath)).Should().Equal(
                (DifferenceType.Removed, "Children[0]"),
                (DifferenceType.Removed, "Children[1]"),
                (DifferenceType.Added, "Children[0]"),
                (DifferenceType.Added, "Children[1]"));

        ObjectDiffer.Create().IgnoreCollectionOrder().Compare(Create("x"), Create("x")).IsEqual.Should().BeTrue();
    }

    [Fact]
    public void Compare_DenselySharedGraph_FinishesQuickly()
    {
        // Every level refers to the next one twice, so there are 2^30 paths to the last node.
        static Node Create()
        {
            var node = new Node("leaf");
            for (var i = 0; i < 15; i++)
                node = new Node("level") { Children = { node, node } };
            return node;
        }

        var result = ObjectDiffer.Create().MaxDepth(100).Compare(Create(), Create());

        result.IsEqual.Should().BeTrue();
        result.Statistics.VisitedObjects.Should().BeLessThan(1000);
    }

    [Fact]
    public void Compare_BeyondMaxDepth_ReportsTruncation()
    {
        var a = new Node("a") { Children = { new Node("b") } };
        var b = new Node("a") { Children = { new Node("x") } };

        var shallow = ObjectDiffer.Create().MaxDepth(2).Compare(a, b);
        shallow.IsEqual.Should().BeTrue();
        shallow.IsTruncated.Should().BeTrue();
        shallow.MaximumDepth.Should().Be(2);

        var deep = ObjectDiffer.Create().MaxDepth(3).Compare(a, b);
        deep.IsEqual.Should().BeFalse();
        deep.IsTruncated.Should().BeFalse("nothing lies beyond the empty Children lists");
    }

    [Fact]
    public void Compare_PairFirstSeenBeyondMaxDepth_IsComparedAgainCloserToTheRoot()
    {
        static object Create(string name)
        {
            var node = new Node("parent") { Children = { new Node(name) } };
            return new object[] { new object[] { new object[] { node } }, node };
        }

        var result = ObjectDiffer.Create().MaxDepth(4).Compare(Create("old"), Create("new"));

        result.Differences.Should().ContainSingle(d => d.PropertyPath == "[1].Children[0].Name");
    }

    [Fact]
    public void Compare_ExtremelyDeepGraph_ThrowsInsteadOfCrashing()
    {
        static Node Create()
        {
            var node = new Node("leaf");
            for (var i = 0; i < 200_000; i++)
                node = new Node("level") { Children = { node } };
            return node;
        }

        var act = () => ObjectDiffer.Create().MaxDepth(int.MaxValue - 1).Compare(Create(), Create());

        act.Should().Throw<InsufficientExecutionStackException>();
    }

    [Fact]
    public void MaxDifferences_StopsAtLimit()
    {
        var a = Enumerable.Range(0, 100).ToList();
        var b = Enumerable.Range(1000, 100).ToList();

        var limited = ObjectDiffer.Create().MaxDifferences(3).Compare(a, b);
        limited.DifferenceCount.Should().Be(3);
        limited.IsTruncated.Should().BeTrue();

        var unlimited = ObjectDiffer.Create().Compare(a, b);
        unlimited.DifferenceCount.Should().Be(100);
        unlimited.IsTruncated.Should().BeFalse();
    }

    [Fact]
    public void MaxDifferences_ThrowsOnZero()
    {
        var act = () => ObjectDiffer.Create().MaxDifferences(0);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Compare_RandomTrees_FindsExactlyTheChangedValue(bool ignoreOrder)
    {
        var random = new Random(12345);
        var builder = ObjectDiffer.Create();
        if (ignoreOrder)
            builder.IgnoreCollectionOrder();
        var differ = builder.Build();

        for (var iteration = 0; iteration < 300; iteration++)
        {
            var seed = random.Next();
            var original = CreateTree(new Random(seed), 4);
            var copy = CreateTree(new Random(seed), 4);
            if (ignoreOrder)
                Shuffle(copy, random);

            differ.Compare(original, copy).IsEqual.Should().BeTrue("seed {0}", seed);

            var nodes = Flatten(copy).ToList();
            nodes[random.Next(nodes.Count)].Name += "!";
            var result = differ.Compare(original, copy);

            result.IsEqual.Should().BeFalse("seed {0}", seed);
            if (!ignoreOrder)
                result.DifferenceCount.Should().Be(1, "seed {0}", seed);
        }
    }

    private static Node CreateRing(params string[] names)
    {
        var nodes = names.Select(n => new Node(n)).ToList();
        for (var i = 0; i < nodes.Count; i++)
            nodes[i].Children.Add(nodes[(i + 1) % nodes.Count]);
        return nodes[0];
    }

    private static Node CreateTree(Random random, int depth)
    {
        var node = new Node("n" + random.Next(4));
        for (var i = depth == 0 ? 0 : random.Next(4); i > 0; i--)
            node.Children.Add(CreateTree(random, depth - 1));
        return node;
    }

    private static void Shuffle(Node node, Random random)
    {
        var shuffled = node.Children.OrderBy(_ => random.Next()).ToList();
        node.Children.Clear();
        node.Children.AddRange(shuffled);
        shuffled.ForEach(c => Shuffle(c, random));
    }

    private static IEnumerable<Node> Flatten(Node node) => node.Children.SelectMany(Flatten).Prepend(node);
}

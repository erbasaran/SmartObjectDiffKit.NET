using AwesomeAssertions;
using SmartObjectDiffKit.UnitTests.TestModels;
using System.Globalization;
using System.Net;
using System.Numerics;

namespace SmartObjectDiffKit.UnitTests;

public class MemberComparisonTests
{
    [Fact]
    public void Compare_ValueTuples_ComparesItems()
    {
        var result = ObjectDiffer.Create().Compare((1, "a", true), (1, "b", false));
        result.Differences.Select(d => d.PropertyPath).Should().Equal("Item2", "Item3");
    }

    [Fact]
    public void Compare_PublicFields_AreComparedAndHonorAttributes()
    {
        var a = new FieldModel { Value = 1, Ignored = 1 };
        var b = new FieldModel { Value = 2, Ignored = 2 };

        ObjectDiffer.Create().Compare(a, b).Differences.Should().ContainSingle(d => d.PropertyPath == "Shown Value");
    }

    [Fact]
    public void Compare_PropertyHiddenByDerivedType_UsesDerivedProperty()
    {
        var result = ObjectDiffer.Create().Compare(new HidingModel { Id = "a" }, new HidingModel { Id = "b" });
        result.Differences.Should().ContainSingle(d => d.PropertyPath == "Id" && Equals(d.NewValue, "b"));
    }

    [Fact]
    public void Compare_TypeWithoutPublicState_UsesEquals()
    {
        ObjectDiffer.Create().Compare(new OpaqueValue(1), new OpaqueValue(1)).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(new OpaqueValue(1), new OpaqueValue(2)).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Compare_StructWithParameterlessConstructor_TreatsZeroAsDefault()
    {
        var result = ObjectDiffer.Create().IgnoreDefaultValues().Compare(
            new { Value = default(PointStruct) }, new { Value = new PointStruct { X = 1 } });
        result.IsEqual.Should().BeTrue();
    }

    public static TheoryData<object, object> DifferentScalars => new()
    {
        { new BigInteger(6), new BigInteger(10) },
        { new Uri("/a", UriKind.Relative), new Uri("/b", UriKind.Relative) },
        { new Uri("http://host/#a"), new Uri("http://host/#b") },
        { new Version(1, 2), new Version(1, 3) },
        { typeof(int), typeof(string) },
        { IPAddress.Loopback, IPAddress.Broadcast },
        { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) },
        { double.NaN, 1.0 },
#if NET
        { (Int128)1, (Int128)2 },
        { (Half)1, (Half)2 },
        { new DateOnly(2024, 1, 1), new DateOnly(2024, 1, 2) },
        { new TimeOnly(1, 0), new TimeOnly(2, 0) },
#endif
    };

    [Theory]
    [MemberData(nameof(DifferentScalars), DisableDiscoveryEnumeration = true)]
    public void Compare_FrameworkScalars_AreComparedAsOneValue(object a, object b)
    {
        ObjectDiffer.Create().Compare(a, a).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().Compare(a, b).Differences.Should().ContainSingle()
            .Which.DifferenceType.Should().Be(DifferenceType.Modified);
    }

    [Fact]
    public void Compare_CountsEachPropertyOnce()
    {
        var result = ObjectDiffer.Create().Compare(new SimpleObject { Id = 1 }, new SimpleObject { Id = 2 });
        result.ComparedPropertyCount.Should().Be(3);
        result.ComparedObjectCount.Should().Be(4);
        result.MaximumDepth.Should().Be(1);
    }

    [Fact]
    public void Compare_NullableMembers_DetectsEveryTransition()
    {
        static DiffResult Compare(int? x, int? y) => ObjectDiffer.Create().Compare(new { Value = x }, new { Value = y });

        Compare(1, 1).IsEqual.Should().BeTrue();
        Compare(null, null).IsEqual.Should().BeTrue();
        Compare(1, 2).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.Modified);
        Compare(null, 0).Differences.Should().ContainSingle(d => d.DifferenceType == DifferenceType.NullChanged);
    }

    [Fact]
    public void IgnoreProperty_ByExpression_OnlyAffectsThatTypeAndDerivedTypes()
    {
        var differ = ObjectDiffer.Create().IgnoreProperty<Animal>(x => x.Name).Build();

        differ.Compare(new Dog { Name = "a" }, new Dog { Name = "b" }).IsEqual.Should().BeTrue();
        differ.Compare(new Node("a"), new Node("b")).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void IgnoreProperty_ByNestedExpression_IgnoresNestedMember()
    {
        var a = new Customer { Name = "x", Address = new Address { City = "a", Street = "a" } };
        var b = new Customer { Name = "x", Address = new Address { City = "b", Street = "b" } };

        ObjectDiffer.Create().IgnoreProperty<Customer>(x => x.Address!.City).Compare(a, b)
            .Differences.Should().ContainSingle(d => d.PropertyPath == "Address.Street");
    }

    [Fact]
    public void IgnoreReadOnlyProperties_IgnoresGetterOnlyMembers()
    {
        ObjectDiffer.Create().IgnoreReadOnlyProperties().Compare(new { Id = 1 }, new { Id = 2 }).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().IgnoreReadOnlyProperties()
            .Compare(new SimpleObject { Id = 1 }, new SimpleObject { Id = 2 }).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void IgnoreNullValues_IgnoresPropertyThatIsNullOnEitherSide()
    {
        var differ = ObjectDiffer.Create().IgnoreNullValues().Build();

        differ.Compare(new Customer { Email = null }, new Customer { Email = "x" }).IsEqual.Should().BeTrue();
        differ.Compare(new Customer { Email = "x" }, new Customer { Email = null }).IsEqual.Should().BeTrue();
        differ.Compare(new Customer { Id = 0 }, new Customer { Id = 1 }).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void IgnoreDefaultValues_IgnoresPropertyThatIsDefaultOnEitherSide()
    {
        var differ = ObjectDiffer.Create().IgnoreDefaultValues().Build();

        differ.Compare(new Customer { Id = 0 }, new Customer { Id = 1 }).IsEqual.Should().BeTrue();
        differ.Compare(new Customer { Id = 2 }, new Customer { Id = 1 }).IsEqual.Should().BeFalse();
    }

    [Fact]
    public void UseCulture_AppliesCultureCasingRules()
    {
        var turkish = new CultureInfo("tr-TR");

        ObjectDiffer.Create().CaseInsensitive().UseCulture(turkish).Compare("ISPARTA", "ısparta").IsEqual.Should().BeTrue();
        ObjectDiffer.Create().CaseInsensitive().UseCulture(turkish).Compare("TITLE", "title").IsEqual.Should().BeFalse();
        ObjectDiffer.Create().CaseInsensitive().Compare("TITLE", "title").IsEqual.Should().BeTrue();
    }

    [Theory]
    [InlineData("a  b", "a b")]
    [InlineData("a\t b", "a b")]
    [InlineData("a\nb", "a b")]
    [InlineData("a b", "a \r\n b")]
    [InlineData("  a", " a")]
    public void NormalizeWhitespace_TreatsRunsAsOneSpace(string x, string y)
    {
        ObjectDiffer.Create().NormalizeWhitespace().Compare(x, y).IsEqual.Should().BeTrue();
        ObjectDiffer.Create().NormalizeWhitespace().Compare(x, "ab").IsEqual.Should().BeFalse();
    }

    [Fact]
    public void Build_IsNotAffectedByLaterBuilderChanges()
    {
        var builder = ObjectDiffer.Create();
        var differ = builder.Build();
        builder.IgnoreProperty("Id").MaxDepth(1).IgnoreProperty<SimpleObject>(x => x.Name).IgnoreProperty((_, _) => true);

        differ.Compare(new SimpleObject { Id = 1 }, new SimpleObject { Id = 2 }).IsEqual.Should().BeFalse();
    }

    private sealed class FieldModel
    {
        [DiffDisplayName("Shown Value")]
        public int Value;

        [DiffIgnore]
        public int Ignored;
    }

    private class HiddenModel
    {
        public int Id { get; set; }
    }

    private sealed class HidingModel : HiddenModel
    {
        public new string Id { get; set; } = string.Empty;
    }

    private sealed class OpaqueValue(int value)
    {
        private readonly int _value = value;

        public override bool Equals(object? obj) => obj is OpaqueValue other && other._value == _value;
        public override int GetHashCode() => _value;
    }
}

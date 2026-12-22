namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class AttributeSortTests
{
    private static readonly FormatterOptions SortOptions = FormatterOptions.Default with
    {
        WrapMode = WrapMode.None,
        SortAttributes = true,
        AttributeGroups = ["xmlns, xmlns:*", "x:Name", "Grid.Row, Grid.Column", "Margin, Padding", "*"]
    };

    [Theory]
    [InlineData("<Label Text=\"t\" Grid.Column=\"1\" Margin=\"2\" Grid.Row=\"3\" />", "<Label Grid.Row=\"3\" Grid.Column=\"1\" Margin=\"2\" Text=\"t\" />")]
    [InlineData("<Label xmlns:x=\"x\" Text=\"t\" x:Name=\"n\" xmlns=\"a\" />", "<Label xmlns=\"a\" xmlns:x=\"x\" x:Name=\"n\" Text=\"t\" />")]
    [InlineData("<Label xmlns:d=\"d\" d:Text=\"s\" Text=\"t\" />", "<Label xmlns:d=\"d\" Text=\"t\" d:Text=\"s\" />")]
    [InlineData("<Label Text=\"a\nb\" Margin=\"1\" />", "<Label Margin=\"1\" Text=\"a\nb\" />")]
    [InlineData("<Label Padding=\"1\" Margin=\"2\"></Label>", "<Label Margin=\"2\" Padding=\"1\" />")]
    [InlineData("<Label Padding=\"1\" Margin=\"2\">A</Label>", "<Label Margin=\"2\" Padding=\"1\">A</Label>")]
    [InlineData("<Label Padding = \"1\" Margin= '2'></Label >", "<Label Margin='2' Padding=\"1\" />")]
    [InlineData("<Label Padding = \"1\" Margin=\"2\">A</Label >", "<Label Margin=\"2\" Padding=\"1\">A</Label>")]
    [InlineData("<Label />", "<Label />")]
    [InlineData("<Label Text=\"t\" />", "<Label Text=\"t\" />")]
    public void AttributesAreSorted(string source, string expected)
    {
        Assert.Equal(expected, Format(source, SortOptions));
    }

    [Theory]
    [InlineData(false, "<Label Text=\"t\" FontSize=\"2\" BackgroundColor=\"w\" />")]
    [InlineData(true, "<Label BackgroundColor=\"w\" FontSize=\"2\" Text=\"t\" />")]
    public void SameRankUsesOriginalOrderOrName(bool byName, string expected)
    {
        var options = SortOptions with { SortAttributesByName = byName };

        Assert.Equal(expected, Format("<Label Text=\"t\" FontSize=\"2\" BackgroundColor=\"w\" />", options));
    }

    [Fact]
    public void FirstLineAttributesPrecedeSortedAttributes()
    {
        var options = SortOptions with { FirstLineAttributes = ["Text"] };

        Assert.Equal("<Label Text=\"t\" Grid.Row=\"3\" Margin=\"2\" />", Format("<Label Margin=\"2\" Text=\"t\" Grid.Row=\"3\" />", options));
    }

    [Theory]
    [InlineData(false, "<Label Grid.Column=\"1\" Grid.Row=\"3\" Text=\"t\" Margin=\"2\" />")]
    [InlineData(true, "<Label Grid.Row=\"3\" Grid.Column=\"1\" Margin=\"2\" Text=\"t\" />")]
    public void FirstLineAttributesOfSamePatternFollowSortAttributes(bool sort, string expected)
    {
        var options = SortOptions with { SortAttributes = sort, FirstLineAttributes = ["Grid.*"] };

        Assert.Equal(expected, Format("<Label Text=\"t\" Grid.Column=\"1\" Margin=\"2\" Grid.Row=\"3\" />", options));
    }

    [Fact]
    public void ProtectedElementsAreNotSorted()
    {
        const string source = "<Grid xml:space=\"preserve\"><Label Text=\"t\" Margin=\"1\" /></Grid>";

        Assert.Equal(source, Format(source, SortOptions));
    }

    [Fact]
    public void SortedAttributesAreWrapped()
    {
        var options = SortOptions with
        {
            WrapMode = WrapMode.Attributes,
            MaxAttributesOnOneLine = 1,
            MaxAttributesPerLine = 4,
            FillFirstLine = true,
            SeparateAttributeGroups = true,
            SeparateCatchAllAttributes = false
        };

        Assert.Equal(
            "<Button Grid.Row=\"1\" Grid.Column=\"2\"\n        Margin=\"3\"\n        Text=\"a\" Command=\"c\" />",
            Format("<Button Text=\"a\" Grid.Column=\"2\" Command=\"c\" Margin=\"3\" Grid.Row=\"1\" />", options));
    }

    [Fact]
    public void NoWrapElementsAreSorted()
    {
        var options = SortOptions with { WrapMode = WrapMode.Attributes, NoWrapElements = ["Setter"], AttributeGroups = ["Property, Value"] };

        Assert.Equal("<Setter Property=\"A\" Value=\"1\" />", Format("<Setter Value=\"1\"\n        Property=\"A\" />", options));
    }

    [Fact]
    public void UnchangedOrderUsesWhitespaceEdits()
    {
        var result = XamlFormatter.Format("<Label   Margin=\"1\"  Text=\"t\"/>", SortOptions, TestContext.Current.CancellationToken);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.NotEmpty(result.Edits);
        Assert.All(result.Edits, static x => Assert.True(String.IsNullOrWhiteSpace(x.Replacement)));
    }

    [Theory]
    [InlineData("<Label Text=\"t\"  Margin=\"1\"/>")]
    [InlineData("<Label Text = \"t\"  Margin= \"1\"/>")]
    public void ReorderedTagUsesSingleEdit(string source)
    {
        var result = XamlFormatter.Format(source, SortOptions, TestContext.Current.CancellationToken);

        var edit = Assert.Single(result.Edits);
        Assert.Equal(new TextEdit(6, source.Length - 8, " Margin=\"1\" Text=\"t\" "), edit);
    }

    [Fact]
    public void SortRequiresGroups()
    {
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { SortAttributes = true }, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(" B=\"2\" A=\"1\" ", true)]
    [InlineData(" B = \"2\" A=\"1\" ", true)]
    [InlineData(" B='2' A=\"1\" ", false)]
    [InlineData(" C=\"2\" A=\"1\" ", false)]
    [InlineData(" B=\"2\" ", false)]
    [InlineData(" B=\"2\" B=\"2\" ", false)]
    [InlineData(" B=\"3\" A=\"1\" ", false)]
    [InlineData(" B=\"2\" A=\"1\" C=\"3\" ", false)]
    [InlineData(" B=\"2\" A=\"1\"></Grid><Grid ", false)]
    public void SafetyCheckComparesAttributes(string replacement, bool expected)
    {
        const string source = "<Grid A=\"1\" B=\"2\" />";
        var tokens = XamlScanner.Scan(source, TestContext.Current.CancellationToken).Tokens.Span;

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(5, 13, replacement)], tokens, FormatterOptions.Default, false, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("<Grid A=\"1\" B=\"2\" />", 6, 11, "B=\"2\" A=\"1\"")]
    [InlineData("<Grid A=\"1\" />", 5, 8, " A=\"2\" ")]
    [InlineData("<Grid A=\"1\" B=\"2\" />", 5, 1, "x")]
    public void SafetyCheckRejectsEditsOutsideAttributeRegions(string source, int offset, int length, string replacement)
    {
        var tokens = XamlScanner.Scan(source, TestContext.Current.CancellationToken).Tokens.Span;

        Assert.False(XamlFormatter.IsSafe(source, [new TextEdit(offset, length, replacement)], tokens, FormatterOptions.Default, false, TestContext.Current.CancellationToken));
    }

    private static string Format(string source, FormatterOptions options)
    {
        var token = TestContext.Current.CancellationToken;
        var result = XamlFormatter.Format(source, options, token);
        Assert.Equal(FormatStatus.Success, result.Status);

        var output = TextEdits.Apply(source, result.Edits);
        var second = XamlFormatter.Format(output, options, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);
        return output;
    }
}

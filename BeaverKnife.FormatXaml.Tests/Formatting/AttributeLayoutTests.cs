namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class AttributeLayoutTests
{
    private static readonly FormatterOptions IndentOptions = FormatterOptions.Default with
    {
        AttributeIndent = AttributeIndent.Indent,
        MaxAttributesOnOneLine = 1,
        MaxAttributesPerLine = 4
    };

    private static readonly FormatterOptions GroupOptions = IndentOptions with
    {
        SeparateAttributeGroups = true,
        AttributeGroups = ["x:Name, Name", "Grid.*", "Margin, Padding", "*", "*:*"]
    };

    [Theory]
    [InlineData("<Setter A=\"1\"\n    B=\"2\" C=\"3\" />", "<Setter A=\"1\" B=\"2\" C=\"3\" />")]
    [InlineData("<x:Axis xmlns:x=\"x\" A=\"1\" B=\"2\" />", "<x:Axis xmlns:x=\"x\" A=\"1\" B=\"2\" />")]
    [InlineData("<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\" />")]
    [InlineData("<setter A=\"1\" B=\"2\" C=\"3\" />", "<setter A=\"1\"\n        B=\"2\"\n        C=\"3\" />")]
    public void NoWrapElements(string source, string expected)
    {
        var options = FormatterOptions.Default with { NoWrapElements = ["Setter", "x:Axis"] };

        Assert.Equal(expected, Format(source, options));
    }

    [Fact]
    public void GroupsAreSeparated()
    {
        Assert.Equal(
            "<Button xmlns:x=\"x\"\n    x:Name=\"a\"\n    Grid.Row=\"1\" Grid.Column=\"2\"\n    Margin=\"4\" Padding=\"8\"\n    Text=\"t\" Command=\"c\" />",
            Format("<Button xmlns:x=\"x\" x:Name=\"a\" Grid.Row=\"1\" Grid.Column=\"2\" Margin=\"4\" Padding=\"8\" Text=\"t\" Command=\"c\" />", GroupOptions));
    }

    [Fact]
    public void GroupIsSplitByAttributesPerLine()
    {
        Assert.Equal(
            "<Grid A=\"1\"\n    Grid.Row=\"1\" Grid.Column=\"2\"\n    Grid.RowSpan=\"3\" />",
            Format("<Grid A=\"1\" Grid.Row=\"1\" Grid.Column=\"2\" Grid.RowSpan=\"3\" />", GroupOptions with { MaxAttributesPerLine = 2 }));
    }

    [Fact]
    public void SeparatedGroupIsNotMoved()
    {
        Assert.Equal(
            "<Grid A=\"1\"\n    Margin=\"1\"\n    B=\"2\"\n    Padding=\"3\" />",
            Format("<Grid A=\"1\" Margin=\"1\" B=\"2\" Padding=\"3\" />", GroupOptions));
    }

    [Fact]
    public void UnmatchedAttributesShareImplicitGroup()
    {
        var options = IndentOptions with { SeparateAttributeGroups = true, AttributeGroups = ["Margin"] };

        Assert.Equal(
            "<Grid A=\"1\"\n    B=\"2\"\n    Margin=\"1\"\n    C=\"3\" D=\"4\" />",
            Format("<Grid A=\"1\" B=\"2\" Margin=\"1\" C=\"3\" D=\"4\" />", options));
    }

    [Fact]
    public void GroupsWithFirstAttributeOnNextLine()
    {
        Assert.Equal(
            "<Grid\n    Grid.Row=\"1\" Grid.Column=\"2\"\n    Margin=\"1\" />",
            Format("<Grid Grid.Row=\"1\" Grid.Column=\"2\" Margin=\"1\" />", GroupOptions with { FirstAttributeOnSameLine = false }));
    }

    [Fact]
    public void GroupsAreIgnoredWithoutSeparation()
    {
        Assert.Equal(
            "<Grid A=\"1\"\n    Margin=\"1\" B=\"2\" Padding=\"3\" />",
            Format("<Grid A=\"1\" Margin=\"1\" B=\"2\" Padding=\"3\" />", GroupOptions with { SeparateAttributeGroups = false }));
    }

    [Theory]
    [InlineData(20, "<Grid A=\"1\"\n    BB=\"2\" CCC=\"3\"\n    DDDD=\"4\"\n    EEEEE=\"5\" />")]
    [InlineData(5, "<Grid A=\"1\"\n    BB=\"2\"\n    CCC=\"3\"\n    DDDD=\"4\"\n    EEEEE=\"5\" />")]
    [InlineData(100, "<Grid A=\"1\"\n    BB=\"2\" CCC=\"3\" DDDD=\"4\" EEEEE=\"5\" />")]
    public void MaxLineLength(int maxLineLength, string expected)
    {
        var options = IndentOptions with { MaxAttributesPerLine = null, MaxLineLength = maxLineLength };

        Assert.Equal(expected, Format("<Grid A=\"1\" BB=\"2\" CCC=\"3\" DDDD=\"4\" EEEEE=\"5\" />", options));
    }

    [Fact]
    public void MaxLineLengthDoesNotWrapTagsWithinLimit()
    {
        var options = IndentOptions with { MaxAttributesOnOneLine = 10, MaxLineLength = 5 };

        Assert.Equal("<Grid A=\"1\" BB=\"2\" />", Format("<Grid A=\"1\"\n BB=\"2\" />", options));
    }

    [Theory]
    [InlineData(17, "<Grid A=\"1\"\n\tBB=\"2\"\n\tCCC=\"3\" />")]
    [InlineData(18, "<Grid A=\"1\"\n\tBB=\"2\" CCC=\"3\" />")]
    public void MaxLineLengthCountsTabs(int maxLineLength, string expected)
    {
        var options = IndentOptions with { MaxAttributesPerLine = null, MaxLineLength = maxLineLength, IndentStyle = IndentStyle.Tab };

        Assert.Equal(expected, Format("<Grid A=\"1\" BB=\"2\" CCC=\"3\" />", options));
    }

    [Theory]
    [InlineData(12, "<Grid A=\"1\"\n    B=\"x\nyyyyyyyy\"\n    C=\"3\" />")]
    [InlineData(15, "<Grid A=\"1\"\n    B=\"x\nyyyyyyyy\" C=\"3\" />")]
    public void MaxLineLengthUsesLastLineOfMultilineValue(int maxLineLength, string expected)
    {
        var options = IndentOptions with { MaxAttributesPerLine = null, MaxLineLength = maxLineLength };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"x\nyyyyyyyy\" C=\"3\" />", options));
    }

    [Theory]
    [InlineData(2, null, "<Grid A=\"1\" B=\"2\"\n      C=\"3\" D=\"4\" />")]
    [InlineData(4, null, "<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />")]
    [InlineData(null, 17, "<Grid A=\"1\" B=\"2\"\n      C=\"3\" D=\"4\" />")]
    public void FillFirstLine(int? perLine, int? maxLineLength, string expected)
    {
        var options = FormatterOptions.Default with { MaxAttributesOnOneLine = 1, MaxAttributesPerLine = perLine, MaxLineLength = maxLineLength, FillFirstLine = true };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />", options));
    }

    [Fact]
    public void FillFirstLineWithGroups()
    {
        var options = GroupOptions with { FillFirstLine = true, AttributeGroups = ["A, B", "*"] };

        Assert.Equal("<Grid A=\"1\" B=\"2\"\n    C=\"3\" D=\"4\" />", Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />", options));
    }

    [Fact]
    public void FillFirstLineRequiresFirstAttributeOnSameLine()
    {
        var options = FormatterOptions.Default with { MaxAttributesPerLine = 2, FirstAttributeOnSameLine = false };

        Assert.Equal(Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options), Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options with { FillFirstLine = true }));
    }

    [Theory]
    [InlineData("<Window>\n  <Grid A=\"1\" B=\"2\" C=\"3\">\n  </Grid>\n</Window>", "<Window>\n  <Grid A=\"1\"\n        B=\"2\"\n        C=\"3\"\n  >\n  </Grid>\n</Window>")]
    [InlineData("<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\"\n/>")]
    [InlineData("\t<Grid A=\"1\" B=\"2\" C=\"3\" />", "\t<Grid A=\"1\"\n\t      B=\"2\"\n\t      C=\"3\"\n\t/>")]
    [InlineData("  <Window><Grid A=\"1\" B=\"2\" C=\"3\" /></Window>", "  <Window><Grid A=\"1\"\n                B=\"2\"\n                C=\"3\"\n  /></Window>")]
    [InlineData("<Grid A=\"1\" B=\"2\" />", "<Grid A=\"1\" B=\"2\" />")]
    public void ClosingBracketOnNewLine(string source, string expected)
    {
        var options = FormatterOptions.Default with { ClosingBracketOnNewLine = true };

        Assert.Equal(expected, Format(source, options));
    }

    [Fact]
    public void ClosingBracketStaysOnSingleLineTag()
    {
        var options = FormatterOptions.Default with { ClosingBracketOnNewLine = true, MaxAttributesOnOneLine = 0 };

        Assert.Equal("<Grid A=\"1\" />", Format("<Grid A=\"1\"   />", options));
    }

    [Theory]
    [InlineData("<Grid   />", "<Grid/>")]
    [InlineData("<Grid A=\"1\" />", "<Grid A=\"1\"/>")]
    [InlineData("<Grid A=\"1\" >\n</Grid>", "<Grid A=\"1\">\n</Grid>")]
    [InlineData("<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\"/>")]
    public void NoSpaceBeforeClosingSlash(string source, string expected)
    {
        var options = FormatterOptions.Default with { SpaceBeforeClosingSlash = false };

        Assert.Equal(expected, Format(source, options));
    }

    [Fact]
    public void InvalidOptionsThrow()
    {
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { MaxLineLength = 0 }, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { TabWidth = 0 }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { NoWrapElements = [string.Empty] }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { NoWrapElements = ["a:b:c"] }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { SeparateAttributeGroups = true }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { AttributeGroups = ["a b"] }, token));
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

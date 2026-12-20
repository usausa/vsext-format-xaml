namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class TagLayoutTests
{
    private static readonly FormatterOptions IndentOptions = FormatterOptions.Default with { AttributeIndent = AttributeIndent.Indent };

    private static readonly FormatterOptions NoBreakOptions = FormatterOptions.Default with { BreakElements = false };

    private static readonly FormatterOptions PackingIndentOptions = PackingOptions.Default with { AttributeIndent = AttributeIndent.Indent };

    [Fact]
    public void AttributesAreAlignedByDefault()
    {
        Assert.Equal(
            "<Window>\n    <Grid A=\"1\"\n          B=\"2\"\n          C=\"3\" />\n</Window>",
            Format("<Window>\n    <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Window>", FormatterOptions.Default));
    }

    [Fact]
    public void AlignedAttributesAreKept()
    {
        const string source = "<Window xmlns=\"a\"\n        xmlns:x=\"b\"\n        x:Class=\"c\">\n    <x:Grid A=\"1\"\n            B=\"2\"\n            C=\"3\" />\n</Window>";

        Assert.Equal(source, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void AlignmentKeepsTabs()
    {
        Assert.Equal(
            "<Window>\n\t<Grid A=\"1\"\n\t      B=\"2\"\n\t      C=\"3\" />\n</Window>",
            Format("<Window>\n  <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Window>", FormatterOptions.Default with { IndentStyle = IndentStyle.Tab }));
    }

    [Fact]
    public void AlignmentUsesFormattedTextBeforeElement()
    {
        Assert.Equal(
            "<Window><Grid A=\"1\" /><Grid A=\"1\"\n                            B=\"2\"\n                            C=\"3\" /></Window>",
            Format("<Window   ><Grid   A=\"1\"/><Grid A=\"1\" B=\"2\" C=\"3\" /></Window>", NoBreakOptions));
    }

    [Fact]
    public void AlignmentFollowsWrappedPreviousElement()
    {
        Assert.Equal(
            "<A X=\"1\"\n   Y=\"2\"\n   Z=\"3\"><B P=\"1\"\n            Q=\"2\"\n            R=\"3\" /></A>",
            Format("<A X=\"1\" Y=\"2\" Z=\"3\"><B P=\"1\" Q=\"2\" R=\"3\" /></A>", NoBreakOptions));
    }

    [Theory]
    [InlineData(true, "<Grid A=\"1\"\n      B=\"2\" C=\"3\"\n      D=\"4\" />")]
    [InlineData(false, "<Grid\n    A=\"1\" B=\"2\"\n    C=\"3\" D=\"4\" />")]
    public void AlignmentWithAttributesPerLine(bool firstOnSameLine, string expected)
    {
        var options = PackingOptions.Default with { MaxAttributesPerLine = 2, FirstAttributeOnSameLine = firstOnSameLine };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />", options));
    }

    [Theory]
    [InlineData("<Grid   Width=\"1\"\n   Height=\"2\"   />", "<Grid Width=\"1\" Height=\"2\" />")]
    [InlineData("<Grid/>", "<Grid />")]
    [InlineData("<Grid   />", "<Grid />")]
    [InlineData("<Grid >\n</Grid >", "<Grid>\n</Grid >")]
    [InlineData("<Grid Width=\"1\"\n>\n</Grid>", "<Grid Width=\"1\">\n</Grid>")]
    [InlineData("<Grid Width = \"1\"   Height='2'/>", "<Grid Width = \"1\" Height='2' />")]
    [InlineData("<Grid Tag=\"a>b\"   Name=\"c/>d\"   />", "<Grid Tag=\"a>b\" Name=\"c/>d\" />")]
    public void AttributesWithinLimitAreJoined(string source, string expected)
    {
        Assert.Equal(expected, Format(source, IndentOptions));
    }

    [Fact]
    public void AttributesOverLimitAreWrapped()
    {
        Assert.Equal(
            "<Grid A=\"1\"\n    B=\"2\"\n    C=\"3\" />",
            Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", IndentOptions));
    }

    [Fact]
    public void ContinuationUsesLineIndent()
    {
        Assert.Equal(
            "<Window>\n    <Grid A=\"1\"\n        B=\"2\"\n        C=\"3\" />\n</Window>",
            Format("<Window>\n  <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Window>", IndentOptions));
    }

    [Fact]
    public void ContinuationUsesLineIndentWhenTextPrecedesElement()
    {
        Assert.Equal(
            "<Root>\n    <Window><Grid A=\"1\"\n        B=\"2\"\n        C=\"3\" /></Window>\n</Root>",
            Format("<Root>\n  <Window><Grid A=\"1\" B=\"2\" C=\"3\" /></Window>\n</Root>", IndentOptions with { BreakElements = false }));
    }

    [Fact]
    public void FirstAttributeOnNextLine()
    {
        var options = IndentOptions with { FirstAttributeOnSameLine = false };

        Assert.Equal(
            "<Grid\n    A=\"1\"\n    B=\"2\"\n    C=\"3\" />",
            Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
    }

    [Theory]
    [InlineData(true, "<Grid A=\"1\"\n    B=\"2\" C=\"3\"\n    D=\"4\" E=\"5\" />")]
    [InlineData(false, "<Grid\n    A=\"1\" B=\"2\"\n    C=\"3\" D=\"4\"\n    E=\"5\" />")]
    public void MaxAttributesPerLine(bool firstOnSameLine, string expected)
    {
        var options = PackingIndentOptions with { MaxAttributesPerLine = 2, FirstAttributeOnSameLine = firstOnSameLine };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" E=\"5\" />", options));
    }

    [Theory]
    [InlineData(true, "<Grid A=\"1\"\n    B=\"2\" C=\"3\" D=\"4\" />")]
    [InlineData(false, "<Grid\n    A=\"1\" B=\"2\" C=\"3\" D=\"4\" />")]
    public void UnlimitedAttributesPerLine(bool firstOnSameLine, string expected)
    {
        var options = PackingIndentOptions with { MaxAttributesPerLine = null, FirstAttributeOnSameLine = firstOnSameLine };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />", options));
    }

    [Theory]
    [InlineData(true, "<Grid A=\"1\" />")]
    [InlineData(false, "<Grid\n    A=\"1\" />")]
    public void ZeroAttributesOnOneLineWrapsEveryTag(bool firstOnSameLine, string expected)
    {
        var options = IndentOptions with { MaxAttributesOnOneLine = 0, FirstAttributeOnSameLine = firstOnSameLine };

        Assert.Equal(expected, Format("<Grid A=\"1\" />", options));
    }

    [Fact]
    public void NoneModeJoinsAttributes()
    {
        var options = IndentOptions with { WrapMode = WrapMode.None };

        Assert.Equal(
            "<Grid A=\"1\" B=\"2\" C=\"3\" />",
            Format("<Grid A=\"1\"\n    B=\"2\"\n    C=\"3\"\n    />", options));
    }

    [Fact]
    public void TabIndent()
    {
        var options = IndentOptions with { IndentStyle = IndentStyle.Tab };

        Assert.Equal(
            "<Window>\n\t<Grid A=\"1\"\n\t\tB=\"2\"\n\t\tC=\"3\" />\n</Window>",
            Format("<Window>\n\t<Grid A=\"1\" B=\"2\" C=\"3\" />\n</Window>", options));
    }

    [Fact]
    public void IndentSize()
    {
        var options = IndentOptions with { IndentSize = 2 };

        Assert.Equal(
            "<Grid A=\"1\"\n  B=\"2\"\n  C=\"3\" />",
            Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
    }

    [Fact]
    public void MultilineValueIsPreservedAndCountedOnce()
    {
        Assert.Equal(
            "<Grid A=\"x\n  y\"\n    B=\"2\"\n    C=\"3\" />",
            Format("<Grid A=\"x\n  y\" B=\"2\" C=\"3\" />", IndentOptions));
    }

    [Theory]
    [InlineData("<Window>\r\n<Grid A=\"1\" B=\"2\" C=\"3\" />\r\n</Window>", "<Window>\r\n<Grid A=\"1\"\r\n    B=\"2\"\r\n    C=\"3\" />\r\n</Window>")]
    [InlineData("<Window>\n<Grid A=\"1\" B=\"2\" C=\"3\" />\r\n</Window>", "<Window>\n<Grid A=\"1\"\n    B=\"2\"\n    C=\"3\" />\r\n</Window>")]
    [InlineData("<Window>\r\n<Grid A=\"1\" B=\"2\" C=\"3\" />\n</Window>\n", "<Window>\r\n<Grid A=\"1\"\n    B=\"2\"\n    C=\"3\" />\n</Window>\n")]
    [InlineData("<Window>\r<Grid A=\"1\" B=\"2\" C=\"3\" />\r</Window>", "<Window>\r<Grid A=\"1\"\r    B=\"2\"\r    C=\"3\" />\r</Window>")]
    [InlineData("<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n    B=\"2\"\n    C=\"3\" />")]
    public void LineBreakFollowsInput(string source, string expected)
    {
        Assert.Equal(expected, Format(source, IndentOptions with { IndentElements = false }));
    }

    [Theory]
    [InlineData("<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><TextBlock xml:space=\"preserve\"   A=\"1\"   B=\"2\"><Run   Text=\"x\"/></TextBlock></Window>")]
    [InlineData("<Window xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><x:Code  ><![CDATA[ <Grid   A=\"1\"/> ]]></x:Code></Window>")]
    public void ProtectedTagsAreUnchanged(string source)
    {
        Assert.Equal(source, Format(source, IndentOptions with { BreakElements = false }));
    }

    [Fact]
    public void TextAndEndTagsAreUnchanged()
    {
        const string source = "<Window>  text  <!--  <Grid   A=\"1\"/>  -->  <?pi   x ?>  </Window  >";

        Assert.Equal(source, Format(source, IndentOptions));
    }

    [Fact]
    public void InvalidOptionsThrow()
    {
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", IndentOptions with { MaxAttributesOnOneLine = -1 }, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", IndentOptions with { MaxAttributesPerLine = 0 }, token));
        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", IndentOptions with { IndentSize = 0 }, token));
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

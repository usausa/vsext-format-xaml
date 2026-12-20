namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class RootElementWrapTests
{
    private static readonly FormatterOptions Always = FormatterOptions.Default with { RootElementWrap = RootElementWrap.Always };

    private static readonly FormatterOptions Never = FormatterOptions.Default with { RootElementWrap = RootElementWrap.Never };

    private static readonly Dictionary<string, FormatterOptions> AlwaysVariants = new(StringComparer.Ordinal)
    {
        ["nextLine"] = Always with { FirstAttributeOnSameLine = false },
        ["unlimited"] = PackingOptions.Default with { RootElementWrap = RootElementWrap.Always, MaxAttributesPerLine = null },
        ["closingBracket"] = Always with { ClosingBracketOnNewLine = true },
        ["firstLine"] = Always with { FirstLineAttributes = ["C"] },
        ["wrapModeNone"] = Always with { WrapMode = WrapMode.None },
        ["noWrapElements"] = Always with { NoWrapElements = ["Grid"] }
    };

    [Theory]
    [InlineData("<Grid A=\"1\" B=\"2\">\n    <Button C=\"3\" D=\"4\" />\n</Grid>", "<Grid A=\"1\"\n      B=\"2\">\n    <Button C=\"3\" D=\"4\" />\n</Grid>")]
    [InlineData("<?xml version=\"1.0\"?>\n<!-- a -->\n<Grid A=\"1\" B=\"2\" />", "<?xml version=\"1.0\"?>\n<!-- a -->\n<Grid A=\"1\"\n      B=\"2\" />")]
    [InlineData("<Grid A=\"1\" />", "<Grid A=\"1\" />")]
    [InlineData("<Grid />", "<Grid />")]
    [InlineData("<Grid xml:space=\"preserve\" A=\"1\" />", "<Grid xml:space=\"preserve\" A=\"1\" />")]
    public void AlwaysWrapsRoot(string source, string expected)
    {
        Assert.Equal(expected, Format(source, Always));
    }

    [Theory]
    [InlineData("nextLine", "<Grid A=\"1\" />", "<Grid\n    A=\"1\" />")]
    [InlineData("unlimited", "<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n      B=\"2\" C=\"3\" />")]
    [InlineData("closingBracket", "<Grid A=\"1\" B=\"2\">\n</Grid>", "<Grid A=\"1\"\n      B=\"2\"\n>\n</Grid>")]
    [InlineData("firstLine", "<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid C=\"3\"\n      A=\"1\"\n      B=\"2\" />")]
    [InlineData("wrapModeNone", "<Grid A=\"1\" B=\"2\" C=\"3\">\n    <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Grid>", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\">\n    <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Grid>")]
    [InlineData("noWrapElements", "<Grid A=\"1\" B=\"2\" C=\"3\">\n    <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Grid>", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\">\n    <Grid A=\"1\" B=\"2\" C=\"3\" />\n</Grid>")]
    public void AlwaysFollowsWrapRules(string variant, string source, string expected)
    {
        Assert.Equal(expected, Format(source, AlwaysVariants[variant]));
    }

    [Theory]
    [InlineData("<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\">\n    <Button A=\"1\" B=\"2\" C=\"3\" />\n</Grid>", "<Grid A=\"1\" B=\"2\" C=\"3\">\n    <Button A=\"1\"\n            B=\"2\"\n            C=\"3\" />\n</Grid>")]
    [InlineData("<Grid\n    A=\"1\" />", "<Grid A=\"1\" />")]
    [InlineData("<Grid xml:space=\"preserve\"\n      A=\"1\" />", "<Grid xml:space=\"preserve\"\n      A=\"1\" />")]
    public void NeverPutsRootOnOneLine(string source, string expected)
    {
        Assert.Equal(expected, Format(source, Never));
    }

    [Fact]
    public void NeverIgnoresLineLength()
    {
        var options = Never with { MaxAttributesOnOneLine = 0, MaxLineLength = 10, WrapLongElements = true };

        Assert.Equal("<Grid A=\"1\" B=\"2\" C=\"3\" />", Format("<Grid A=\"1\"\n  B=\"2\" C=\"3\" />", options));
    }

    [Fact]
    public void NeverKeepsSorting()
    {
        var options = Never with { SortAttributes = true, AttributeGroups = ["C", "*"] };

        Assert.Equal("<Grid C=\"3\" A=\"1\" B=\"2\" />", Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
    }

    [Theory]
    [InlineData(false, "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\" />")]
    [InlineData(true, "<Grid A=\"1\" B=\"2\" C=\"3\" />")]
    public void DefaultUsesElementRules(bool noWrap, string expected)
    {
        var options = FormatterOptions.Default with { NoWrapElements = noWrap ? ["Grid"] : [] };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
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

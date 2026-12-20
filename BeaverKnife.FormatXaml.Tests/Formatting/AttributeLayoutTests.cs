namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class AttributeLayoutTests
{
    private static readonly FormatterOptions IndentOptions = PackingOptions.Default with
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

    private static readonly FormatterOptions MarkupExtensionOptions = PackingOptions.Default with
    {
        MaxAttributesOnOneLine = 1,
        MaxAttributesPerLine = 4,
        FillFirstLine = true,
        SeparateMarkupExtensions = true
    };

    private static readonly FormatterOptions LongElementOptions = PackingOptions.Default with
    {
        MaxAttributesOnOneLine = 4,
        MaxLineLength = 18,
        WrapLongElements = true
    };

    private static readonly FormatterOptions FirstLineOptions = PackingOptions.Default with
    {
        FirstLineAttributes = ["Key", "Name", "Grid.*"]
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
    [InlineData(true, "<Grid xmlns:x=\"x\"\n      x:Name=\"a\"\n      x:Uid=\"u\"\n      Grid.Row=\"1\" Grid.Column=\"2\"\n      Margin=\"4\" Padding=\"8\"\n      Text=\"t\"\n      Command=\"c\" />")]
    [InlineData(false, "<Grid xmlns:x=\"x\"\n      x:Name=\"a\" x:Uid=\"u\"\n      Grid.Row=\"1\" Grid.Column=\"2\"\n      Margin=\"4\" Padding=\"8\"\n      Text=\"t\" Command=\"c\" />")]
    public void CatchAllAttributesAreSeparated(bool separate, string expected)
    {
        var options = FormatterOptions.Default with
        {
            MaxAttributesOnOneLine = 1,
            SeparateCatchAllAttributes = separate,
            AttributeGroups = ["xmlns:*", "x:*", "Grid.*", "Margin, Padding", "*"]
        };

        Assert.Equal(expected, Format("<Grid xmlns:x=\"x\" x:Name=\"a\" x:Uid=\"u\" Grid.Row=\"1\" Grid.Column=\"2\" Margin=\"4\" Padding=\"8\" Text=\"t\" Command=\"c\" />", options));
    }

    [Theory]
    [InlineData(null, "<Grid A=\"1\" B=\"2\" C=\"3\"\n      D=\"4\"\n      E=\"5\" />")]
    [InlineData(2, "<Grid A=\"1\" B=\"2\"\n      C=\"3\"\n      D=\"4\"\n      E=\"5\" />")]
    public void UnmatchedAttributesAreSeparated(int? perLine, string expected)
    {
        var options = FormatterOptions.Default with { MaxAttributesOnOneLine = 1, MaxAttributesPerLine = perLine, AttributeGroups = ["A, B, C"] };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" E=\"5\" />", options));
    }

    [Fact]
    public void AttributesArePackedWithoutCatchAllSeparation()
    {
        var options = FormatterOptions.Default with { MaxAttributesPerLine = 2, SeparateCatchAllAttributes = false };

        Assert.Equal("<Grid A=\"1\" B=\"2\"\n      C=\"3\" />", Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
    }

    [Theory]
    [InlineData("<Label A=\"1\" B=\"2\" C=\"{Binding X}\" D=\"4\" E=\"5\" />", "<Label A=\"1\" B=\"2\"\n       C=\"{Binding X}\"\n       D=\"4\" E=\"5\" />")]
    [InlineData("<Label Text=\"{Binding X}\" A=\"1\" B=\"2\" />", "<Label Text=\"{Binding X}\"\n       A=\"1\" B=\"2\" />")]
    [InlineData("<Label A=\"{Binding X}\" B=\"{StaticResource Y}\" C=\"3\" />", "<Label A=\"{Binding X}\"\n       B=\"{StaticResource Y}\"\n       C=\"3\" />")]
    [InlineData("<Label A='{Binding X}' B=\"2\" C=\"3\" />", "<Label A='{Binding X}'\n       B=\"2\" C=\"3\" />")]
    [InlineData("<Label A=\"1\" B=\"{}{0}\" C=\" {Binding}\" D=\"{\" />", "<Label A=\"1\" B=\"{}{0}\" C=\" {Binding}\" D=\"{\" />")]
    public void MarkupExtensionsAreSeparated(string source, string expected)
    {
        Assert.Equal(expected, Format(source, MarkupExtensionOptions));
    }

    [Theory]
    [InlineData(true, "<Label A=\"1\"\n       B=\"2\"\n       C=\"{Binding X}\"\n       D=\"4\" E=\"5\" />")]
    [InlineData(false, "<Label\n    A=\"1\" B=\"2\"\n    C=\"{Binding X}\"\n    D=\"4\" E=\"5\" />")]
    public void MarkupExtensionsAreSeparatedWithoutFillFirstLine(bool firstAttributeOnSameLine, string expected)
    {
        var options = MarkupExtensionOptions with { FillFirstLine = false, FirstAttributeOnSameLine = firstAttributeOnSameLine };

        Assert.Equal(expected, Format("<Label A=\"1\" B=\"2\" C=\"{Binding X}\" D=\"4\" E=\"5\" />", options));
    }

    [Fact]
    public void MarkupExtensionsAreSeparatedAfterSorting()
    {
        var options = MarkupExtensionOptions with { AttributeGroups = ["A", "C", "*"], SortAttributes = true };

        Assert.Equal("<Label A=\"1\" C=\"3\"\n       B=\"{Binding X}\" />", Format("<Label B=\"{Binding X}\" C=\"3\" A=\"1\" />", options));
    }

    [Fact]
    public void MarkupExtensionsAreNotSeparatedInSingleLineTags()
    {
        Assert.Equal("<Label A=\"{Binding X}\" B=\"2\" />", Format("<Label A=\"{Binding X}\"\n B=\"2\" />", MarkupExtensionOptions with { MaxAttributesOnOneLine = 2 }));
    }

    [Fact]
    public void MarkupExtensionsAreNotSeparatedByDefault()
    {
        Assert.Equal(
            "<Label A=\"1\" B=\"2\" C=\"{Binding X}\" D=\"4\"\n       E=\"5\" />",
            Format("<Label A=\"1\" B=\"2\" C=\"{Binding X}\" D=\"4\" E=\"5\" />", MarkupExtensionOptions with { SeparateMarkupExtensions = false }));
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
    [InlineData(18, "<Grid A=\"1\" BB=\"2\" />")]
    [InlineData(17, "<Grid A=\"1\"\n      BB=\"2\" />")]
    public void LongElementsAreWrapped(int maxLineLength, string expected)
    {
        Assert.Equal(expected, Format("<Grid A=\"1\"\n BB=\"2\" />", LongElementOptions with { MaxLineLength = maxLineLength }));
    }

    [Theory]
    [InlineData(22, "<Window>\n    <Grid A=\"1\" BB=\"2\" />\n</Window>")]
    [InlineData(21, "<Window>\n    <Grid A=\"1\"\n          BB=\"2\" />\n</Window>")]
    public void LongElementsAreMeasuredFromOutputIndent(int maxLineLength, string expected)
    {
        Assert.Equal(expected, Format("<Window>\n<Grid A=\"1\" BB=\"2\" />\n</Window>", LongElementOptions with { MaxLineLength = maxLineLength }));
    }

    [Theory]
    [InlineData(true, "<Grid LongName=\"value\" />")]
    [InlineData(false, "<Grid\n    LongName=\"value\" />")]
    public void LongElementsWithOneAttribute(bool firstAttributeOnSameLine, string expected)
    {
        var options = LongElementOptions with { FirstAttributeOnSameLine = firstAttributeOnSameLine };

        Assert.Equal(expected, Format("<Grid LongName=\"value\" />", options));
    }

    [Theory]
    [InlineData(15, "<Grid A=\"x\nyyyyyyyy\" B=\"2\" />")]
    [InlineData(14, "<Grid A=\"x\nyyyyyyyy\"\n      B=\"2\" />")]
    public void LongElementsUseLastLineOfMultilineValue(int maxLineLength, string expected)
    {
        Assert.Equal(expected, Format("<Grid A=\"x\nyyyyyyyy\" B=\"2\" />", LongElementOptions with { MaxLineLength = maxLineLength }));
    }

    [Fact]
    public void LongElementsAreMeasuredAfterSorting()
    {
        var options = LongElementOptions with { MaxLineLength = 15, AttributeGroups = ["A", "B"], SortAttributes = true };

        Assert.Equal("<Grid A=\"x\nyyyyyyyy\" B=\"2\" />", Format("<Grid B=\"2\" A=\"x\nyyyyyyyy\" />", options));
    }

    [Fact]
    public void LongElementsAreSeparatedByGroups()
    {
        var options = LongElementOptions with { MaxLineLength = 20, MaxAttributesPerLine = null, FillFirstLine = true, SeparateAttributeGroups = true, AttributeGroups = ["A", "*"] };

        Assert.Equal("<Grid A=\"1\"\n      B=\"2\" C=\"3\" />", Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options));
    }

    [Fact]
    public void LongElementsAreNotWrappedWhenDisabled()
    {
        Assert.Equal("<Grid A=\"1\" BB=\"2\" />", Format("<Grid A=\"1\"\n BB=\"2\" />", LongElementOptions with { MaxLineLength = 10, NoWrapElements = ["Grid"] }));
        Assert.Equal("<Grid A=\"1\" BB=\"2\" />", Format("<Grid A=\"1\"\n BB=\"2\" />", LongElementOptions with { MaxLineLength = 10, WrapMode = WrapMode.None }));
        Assert.Equal("<Grid A=\"1\" BB=\"2\" />", Format("<Grid A=\"1\"\n BB=\"2\" />", LongElementOptions with { MaxLineLength = 10, WrapLongElements = false }));
    }

    [Theory]
    [InlineData(2, null, "<Grid A=\"1\" B=\"2\"\n      C=\"3\" D=\"4\" />")]
    [InlineData(4, null, "<Grid A=\"1\" B=\"2\" C=\"3\" D=\"4\" />")]
    [InlineData(null, 17, "<Grid A=\"1\" B=\"2\"\n      C=\"3\" D=\"4\" />")]
    public void FillFirstLine(int? perLine, int? maxLineLength, string expected)
    {
        var options = PackingOptions.Default with { MaxAttributesOnOneLine = 1, MaxAttributesPerLine = perLine, MaxLineLength = maxLineLength, FillFirstLine = true };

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
        var options = PackingOptions.Default with { MaxAttributesPerLine = 2, FirstAttributeOnSameLine = false };

        Assert.Equal(Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options), Format("<Grid A=\"1\" B=\"2\" C=\"3\" />", options with { FillFirstLine = true }));
    }

    [Theory]
    [InlineData("<Grid A=\"1\" Name=\"n\" />", "<Grid Name=\"n\" A=\"1\" />")]
    [InlineData("<Grid Name=\"n\" A=\"1\" Key=\"k\" />", "<Grid Key=\"k\" Name=\"n\" A=\"1\" />")]
    [InlineData("<Grid A=\"1\" Grid.Column=\"2\" Grid.Row=\"1\" />", "<Grid Grid.Column=\"2\" Grid.Row=\"1\" A=\"1\" />")]
    [InlineData("<Grid A=\"1\"\n B=\"2\" />", "<Grid A=\"1\" B=\"2\" />")]
    public void FirstLineAttributesAreMovedToFront(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FirstLineOptions with { MaxAttributesOnOneLine = 3 }));
    }

    [Theory]
    [InlineData(true, AttributeIndent.Align, "<Grid Name=\"n\"\n      A=\"1\"\n      B=\"2\" />")]
    [InlineData(false, AttributeIndent.Align, "<Grid Name=\"n\"\n      A=\"1\"\n      B=\"2\" />")]
    [InlineData(true, AttributeIndent.Indent, "<Grid Name=\"n\"\n    A=\"1\"\n    B=\"2\" />")]
    [InlineData(false, AttributeIndent.Indent, "<Grid Name=\"n\"\n    A=\"1\"\n    B=\"2\" />")]
    public void FirstLineAttributesAreOnElementLine(bool firstAttributeOnSameLine, AttributeIndent indent, string expected)
    {
        var options = FirstLineOptions with { FirstAttributeOnSameLine = firstAttributeOnSameLine, AttributeIndent = indent };

        Assert.Equal(expected, Format("<Grid A=\"1\" B=\"2\" Name=\"n\" />", options));
    }

    [Theory]
    [InlineData(1, null, false, "<Grid Key=\"k\" Name=\"n\"\n      A=\"1\"\n      B=\"2\" />")]
    [InlineData(null, null, true, "<Grid Key=\"k\" Name=\"n\"\n      A=\"1\" B=\"2\" />")]
    [InlineData(null, 10, true, "<Grid Key=\"k\" Name=\"n\"\n      A=\"1\"\n      B=\"2\" />")]
    public void FirstLineIsNotLimited(int? perLine, int? maxLineLength, bool fillFirstLine, string expected)
    {
        var options = FirstLineOptions with { MaxAttributesPerLine = perLine, MaxLineLength = maxLineLength, FillFirstLine = fillFirstLine };

        Assert.Equal(expected, Format("<Grid Name=\"n\" A=\"1\" Key=\"k\" B=\"2\" />", options));
    }

    [Fact]
    public void FirstLineIgnoresGroupsAndMarkupExtensions()
    {
        var options = GroupOptions with { SeparateMarkupExtensions = true, FirstLineAttributes = ["Margin", "Style", "Name"] };

        Assert.Equal(
            "<Grid Margin=\"4\" Style=\"{StaticResource S}\" Name=\"n\"\n    Grid.Row=\"1\"\n    A=\"1\" />",
            Format("<Grid Name=\"n\" Grid.Row=\"1\" Style=\"{StaticResource S}\" Margin=\"4\" A=\"1\" />", options));
    }

    [Fact]
    public void FirstLineCanHoldAllAttributes()
    {
        var options = FirstLineOptions with { ClosingBracketOnNewLine = true };

        Assert.Equal("<Grid Key=\"k\" Name=\"n\" Grid.Row=\"1\" />", Format("<Grid Grid.Row=\"1\"\n Name=\"n\" Key=\"k\" />", options));
    }

    [Theory]
    [InlineData("<Window>\n  <Grid A=\"1\" B=\"2\" C=\"3\">\n  <B />\n  </Grid>\n</Window>", "<Window>\n    <Grid A=\"1\"\n          B=\"2\"\n          C=\"3\"\n    >\n        <B />\n    </Grid>\n</Window>")]
    [InlineData("<Grid A=\"1\" B=\"2\" C=\"3\" />", "<Grid A=\"1\"\n      B=\"2\"\n      C=\"3\"\n/>")]
    [InlineData("<Window><Grid A=\"1\" B=\"2\" C=\"3\" /></Window>", "<Window>\n    <Grid A=\"1\"\n          B=\"2\"\n          C=\"3\"\n    />\n</Window>")]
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
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { AttributeGroups = ["a b"] }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { WrapLongElements = true }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { FirstLineAttributes = ["a, b"] }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { FirstLineAttributes = [string.Empty] }, token));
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

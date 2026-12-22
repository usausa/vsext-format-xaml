namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class ExcludedRangeTests
{
    private const string Off = "<!-- @formatter:off -->";

    private const string On = "<!-- @formatter:on -->";

    private static readonly FormatterOptions AllOptions = FormatterOptions.Default with
    {
        MaxBlankLines = 0,
        TrimBlankLines = TrimBlankLines.All,
        MaxAttributesOnOneLine = 0,
        AttributeGroups = ["Text", "*"],
        SortAttributes = true,
        FirstLineAttributes = ["Name"],
        ClosingBracketOnNewLine = true,
        CollapseEmptyElements = CollapseEmptyElements.Whitespace,
        FormatMarkupExtensions = true,
        WrapMarkupExtensions = MarkupExtensionWrap.Always,
        NoWrapMarkupExtensions = [],
        ThicknessAttributes = ["Margin"],
        CommentPadding = 1
    };

    [Theory]
    [InlineData("\n<A   B = \"1\"\n C=\"2\"   Name=\"3\"/>")]
    [InlineData("<A></A><A> </A>\n<A >\n</A >")]
    [InlineData("\n\n\n  <A />\n\n\n\n<A/>  <A/>")]
    [InlineData("\n<A Text=\"{Binding   Name , Mode = OneWay}\" Margin=\"1 , 2\" />")]
    [InlineData("\n<!--a--><!--a\n      b-->")]
    [InlineData("\n<TextBlock>\n  text\n<Run/><Run/></TextBlock>")]
    [InlineData("\n<A><B xml:space=\"preserve\"> <C   /></B></A>")]
    public void ContentIsNotChanged(string content)
    {
        var source = "<Grid>\n    " + Off + content + "\n    " + On + "\n</Grid>";
        var unmarked = source.Replace("@formatter", "formatter", StringComparison.Ordinal);

        Assert.Equal(source, Format(source, FormatterOptions.Default));
        Assert.Equal(source, Format(source, AllOptions));
        Assert.NotEqual(unmarked, Format(unmarked, AllOptions));
    }

    [Theory]
    [InlineData("<Grid>\n" + Off + "\n<A   />\n" + On + "\n<A   />\n</Grid>", "<Grid>\n    " + Off + "\n<A   />\n    " + On + "\n    <A />\n</Grid>")]
    [InlineData("<Grid>\n\n\n\n" + Off + "\n\n\n<A   />\n\n\n" + On + "\n\n\n<A   />\n</Grid>", "<Grid>\n\n    " + Off + "\n\n\n<A   />\n\n    " + On + "\n\n    <A />\n</Grid>")]
    [InlineData("<Grid>" + Off + "<A   /><A   />" + On + "<A   /></Grid>", "<Grid>\n    " + Off + "<A   /><A   />" + On + "\n    <A />\n</Grid>")]
    [InlineData("<Grid><P>" + Off + "<A   /></P  ><A   />" + On + "<A   /></Grid>", "<Grid>\n    <P>\n        " + Off + "<A   /></P  ><A   />" + On + "\n    <A />\n</Grid>")]
    [InlineData("<Grid>" + Off + "<P  >" + On + "<A   /></P  ></Grid>", "<Grid>\n    " + Off + "<P  >\n        " + On + "\n        <A />\n    </P>\n</Grid>")]
    [InlineData("<Grid><A   />" + Off + "<A   /></Grid  >\n\n", "<Grid>\n    <A />" + Off + "<A   /></Grid  >\n\n")]
    [InlineData(Off + "\n<Grid  >\n<A   />\n</Grid  >", Off + "\n<Grid  >\n<A   />\n</Grid  >")]
    [InlineData("<Grid  >" + On + "<A   /></Grid  >", "<Grid>\n    " + On + "\n    <A />\n</Grid>")]
    [InlineData("<P xml:space=\"preserve\">\n" + Off + "\n" + On + "\n<A   /></P>", "<P xml:space=\"preserve\">\n" + Off + "\n" + On + "\n<A   /></P>")]
    [InlineData("<Grid>" + Off + "<P xml:space=\"preserve\">" + On + "<A   /></P><A   /></Grid>", "<Grid>\n    " + Off + "<P xml:space=\"preserve\">" + On + "<A   /></P>\n    <A />\n</Grid>")]
    public void ContentOutsideRangeIsFormatted(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void AttributesAfterRangeAreAligned()
    {
        const string prefix = "<TextBlock>" + Off + "<Run   />" + On + "<Run ";
        var alignment = "\n" + new string(' ', prefix.Length);

        Assert.Equal(
            prefix + "A=\"1\"" + alignment + "B=\"2\"" + alignment + "C=\"3\" /></TextBlock>",
            Format(prefix + "A=\"1\" B=\"2\" C=\"3\"/></TextBlock>", FormatterOptions.Default));
    }

    [Fact]
    public void FormatterCommentsAreFormatted()
    {
        const string source = "<Grid>\n<!--@formatter:off-->\n<A   />\n        <!--\n          @formatter:on\n        -->\n</Grid>";
        const string expected = "<Grid>\n    <!-- @formatter:off -->\n<A   />\n    <!--\n      @formatter:on\n    -->\n</Grid>";

        Assert.Equal(expected, Format(source, FormatterOptions.Default with { CommentPadding = 1 }));
    }

    [Theory]
    [InlineData(true, Off + "\r\n<Grid  >\r\n  <A   />\r\n</Grid>\r\n")]
    [InlineData(false, Off + "\r\n<Grid  >\r\n  <A   />\r\n</Grid>")]
    public void FileSettingsAreAppliedInRange(bool insertFinalNewline, string expected)
    {
        var options = FormatterOptions.Default with { EndOfLine = EndOfLine.CrLf, InsertFinalNewline = insertFinalNewline };

        Assert.Equal(expected, Format(Off + "\n<Grid  >\r  <A   />\n</Grid>\n\n", options));
    }

    [Theory]
    [InlineData("<B X=\"1\" Y=\"2\" />", " X=\"1\" Y=\"2\" ", " Y=\"2\" X=\"1\" ")]
    [InlineData("<B></B>", "></B>", " />")]
    [InlineData("<B Text=\"{Binding   A}\" />", "{Binding   A}", "{Binding A}")]
    public void SafetyCheckRejectsEditsInRange(string content, string text, string replacement)
    {
        var source = "<Grid>" + Off + content + On + content + "</Grid>";

        Assert.False(IsSafe(source, new TextEdit(source.IndexOf(text, StringComparison.Ordinal), text.Length, replacement)));
        Assert.True(IsSafe(source, new TextEdit(source.LastIndexOf(text, StringComparison.Ordinal), text.Length, replacement)));
    }

    private static bool IsSafe(string source, TextEdit edit)
    {
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        return XamlFormatter.IsSafe(source, [edit], tokens, AllOptions, false, token);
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

namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class CommentLayoutTests
{
    private const string Root = "\n<Grid />";

    private const string CodeNamespace = "xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    [Theory]
    [InlineData(1, "<!--a-->", "<!-- a -->")]
    [InlineData(1, "<!--   a  b   -->", "<!-- a  b -->")]
    [InlineData(1, "<!--\ta\t-->", "<!-- a -->")]
    [InlineData(2, "<!-- a -->", "<!--  a  -->")]
    [InlineData(0, "<!--  a  -->", "<!--a-->")]
    [InlineData(0, "<!-- -a -->", "<!---a-->")]
    [InlineData(1, "<!--a > b-->", "<!-- a > b -->")]
    [InlineData(1, "<!--a < b-->", "<!-- a < b -->")]
    [InlineData(1, "<!--a- -->", "<!-- a- -->")]
    public void SingleLineCommentsArePadded(int padding, string comment, string expected)
    {
        Assert.Equal(expected + Root, Format(comment + Root, padding));
    }

    [Theory]
    [InlineData(1, "<!---->")]
    [InlineData(1, "<!--   -->")]
    [InlineData(1, "<!--\n    a\n-->")]
    [InlineData(1, "<!-- a\r\n-->")]
    [InlineData(1, "<!--<Button />-->")]
    [InlineData(1, "<!--#region Header-->")]
    [InlineData(1, "<!-- #endregion -->")]
    [InlineData(0, "<!-- a- -->")]
    [InlineData(null, "<!--a-->")]
    public void CommentsAreKept(int? padding, string comment)
    {
        Assert.Equal(comment + Root, Format(comment + Root, padding));
    }

    [Theory]
    [InlineData("<Grid>\n    <Button /><!--a-->\n</Grid>", "<Grid>\n    <Button /><!-- a -->\n</Grid>")]
    [InlineData("<TextBlock>A<!--a-->B</TextBlock>", "<TextBlock>A<!-- a -->B</TextBlock>")]
    [InlineData("<TextBlock><!--a--><Run A=\"1\" B=\"2\" C=\"3\" /></TextBlock>", "<TextBlock><!-- a --><Run A=\"1\"\n                          B=\"2\"\n                          C=\"3\" /></TextBlock>")]
    [InlineData("<Grid xml:space=\"preserve\"><!--a--></Grid>", "<Grid xml:space=\"preserve\"><!--a--></Grid>")]
    [InlineData("<Grid " + CodeNamespace + ">\n    <x:Code><!--a--></x:Code>\n</Grid>", "<Grid " + CodeNamespace + ">\n    <x:Code><!--a--></x:Code>\n</Grid>")]
    public void CommentsFollowContext(string source, string expected)
    {
        Assert.Equal(expected, Format(source, 1));
    }

    [Fact]
    public void CommentsArePaddedWithSortedAttributes()
    {
        var options = FormatterOptions.Default with { CommentPadding = 1, SortAttributes = true, AttributeGroups = ["B", "*"] };
        var token = TestContext.Current.CancellationToken;
        const string source = "<Grid A=\"1\" B=\"2\">\n    <!--x-->\n</Grid>\n";

        var result = XamlFormatter.Format(source, options, token);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.Equal("<Grid B=\"2\" A=\"1\">\n    <!-- x -->\n</Grid>\n", TextEdits.Apply(source, result.Edits));
    }

    [Fact]
    public void OnlyWhitespaceIsEdited()
    {
        var result = XamlFormatter.Format("<!--\ta  b-->" + Root, FormatterOptions.Default with { CommentPadding = 1 }, TestContext.Current.CancellationToken);

        Assert.Equal([new TextEdit(4, 1, " "), new TextEdit(9, 0, " ")], result.Edits);
    }

    [Theory]
    [InlineData("<!--a- -->", " -->", false)]
    [InlineData("<!-- -->", " -->", false)]
    [InlineData("<!-- a -->", " -->", true)]
    [InlineData("<!-- -a -->", " -a", true)]
    public void SafetyCheckRejectsHyphenBeforeCommentEnd(string comment, string space, bool expected)
    {
        var source = comment + Root;
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var offset = source.IndexOf(space, StringComparison.Ordinal);

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(offset, 1, string.Empty)], tokens, FormatterOptions.Default, false, token));
    }

    [Fact]
    public void NegativePaddingThrows()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format(Root, FormatterOptions.Default with { CommentPadding = -1 }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format(Root, FormatterOptions.Default with { CommentPadding = 101 }, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("<Grid>\n<!-- a\n     b\n-->\n</Grid>", "<Grid>\n    <!-- a\n         b\n    -->\n</Grid>")]
    [InlineData("<Grid>\n        <!--<A>\n            <B />\n        </A>-->\n</Grid>", "<Grid>\n    <!--<A>\n        <B />\n    </A>-->\n</Grid>")]
    [InlineData("<Grid>\n        <!-- a\n      b\n        -->\n</Grid>", "<Grid>\n    <!-- a\n  b\n    -->\n</Grid>")]
    [InlineData("<Grid>\n        <!-- a\n    b -->\n</Grid>", "<Grid>\n    <!-- a\nb -->\n</Grid>")]
    [InlineData("<Grid>\n<!-- a\n\n  \n     b -->\n</Grid>", "<Grid>\n    <!-- a\n\n  \n         b -->\n</Grid>")]
    [InlineData("<Grid>\n<!--\n-->\n</Grid>", "<Grid>\n    <!--\n    -->\n</Grid>")]
    [InlineData("    <!-- a\n         b -->\n<Grid />", "<!-- a\n     b -->\n<Grid />")]
    [InlineData("<Grid>\r\n<!-- a\r\n     b\r\n-->\r\n</Grid>", "<Grid>\r\n    <!-- a\r\n         b\r\n    -->\r\n</Grid>")]
    [InlineData("<Grid>\r<!-- a\r     b -->\r</Grid>", "<Grid>\r    <!-- a\r         b -->\r</Grid>")]
    public void CommentLinesMoveWithCommentStart(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<Grid> <!-- a\n            b --></Grid>", "<Grid>\n    <!-- a\n         b -->\n</Grid>")]
    [InlineData("<Grid>\n<Button/> <!-- a\n               b -->\n</Grid>", "<Grid>\n    <Button /> <!-- a\n                    b -->\n</Grid>")]
    [InlineData("<Grid>\n    <B X=\"1\" Y=\"2\" Z=\"3\" /> <!-- a\n                                 b -->\n</Grid>", "<Grid>\n    <B X=\"1\"\n       Y=\"2\"\n       Z=\"3\" /> <!-- a\n                     b -->\n</Grid>")]
    [InlineData("<Grid>\n<TextBlock>x <!-- a\n                  b --></TextBlock>\n</Grid>", "<Grid>\n    <TextBlock>x <!-- a\n                      b --></TextBlock>\n</Grid>")]
    [InlineData("<Grid>\n<TextBlock><!-- a\n     b --><Run X=\"1\" Y=\"2\" Z=\"3\" /></TextBlock>\n</Grid>", "<Grid>\n    <TextBlock><!-- a\n         b --><Run X=\"1\"\n                   Y=\"2\"\n                   Z=\"3\" /></TextBlock>\n</Grid>")]
    public void CommentLinesMoveAfterOtherText(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void CommentLinesMoveAfterMovedComment()
    {
        Assert.Equal(
            "<Grid>\n    <!-- a\n         b --> <!-- c\n                 d -->\n</Grid>",
            Format("<Grid>\n<!-- a\n     b --> <!-- c\n             d -->\n</Grid>", FormatterOptions.Default with { BreakElements = false }));
    }

    [Theory]
    [InlineData("<Grid>\n    <!-- a\n b\n          c -->\n</Grid>", "<Grid>\n    <!-- a\n b\n          c -->\n</Grid>")]
    [InlineData("<Grid>\n        <!-- a\n            b\n   c\n        -->\n</Grid>", "<Grid>\n    <!-- a\n            b\n   c\n        -->\n</Grid>")]
    [InlineData("<Grid>\n    <Label xml:space=\"preserve\">\n<!-- a\n b --></Label>\n</Grid>", "<Grid>\n    <Label xml:space=\"preserve\">\n<!-- a\n b --></Label>\n</Grid>")]
    [InlineData("<Grid " + CodeNamespace + ">\n<x:Code><!-- a\n b --></x:Code>\n</Grid>", "<Grid " + CodeNamespace + ">\n    <x:Code><!-- a\n b --></x:Code>\n</Grid>")]
    public void CommentLinesAreKept(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void CommentLinesAreKeptWhenDisabled()
    {
        Assert.Equal(
            "<Grid>\n    <!-- a\n     b\n-->\n</Grid>",
            Format("<Grid>\n<!-- a\n     b\n-->\n</Grid>", FormatterOptions.Default with { IndentComments = false }));
    }

    [Theory]
    [InlineData(IndentStyle.Space, "<Grid>\n\t<!--<A>\n\t\t<B />\n\t</A>-->\n</Grid>", "<Grid>\n    <!--<A>\n        <B />\n    </A>-->\n</Grid>")]
    [InlineData(IndentStyle.Space, "<Grid>\n<!--<A>\n\t<B />\n</A>-->\n</Grid>", "<Grid>\n    <!--<A>\n        <B />\n    </A>-->\n</Grid>")]
    [InlineData(IndentStyle.Space, "<Grid>\n    <!--<A>\n\t\t<B />\n    </A>-->\n</Grid>", "<Grid>\n    <!--<A>\n\t\t<B />\n    </A>-->\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n<!--<A>\n\t<B />\n</A>-->\n</Grid>", "<Grid>\n\t<!--<A>\n\t\t<B />\n\t</A>-->\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n    <!-- a\n         b\n    -->\n</Grid>", "<Grid>\n\t<!-- a\n\t     b\n\t-->\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n\t\t\t<!-- a\n\t\t\t     b\n\t\tc -->\n</Grid>", "<Grid>\n\t<!-- a\n\t     b\nc -->\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n\t<A>\n\t<!-- a\n  b\nc -->\n\t</A>\n</Grid>", "<Grid>\n\t<A>\n\t\t<!-- a\n\t  b\n\tc -->\n\t</A>\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n  <!--<A>\n  \t<B />\n  </A>-->\n</Grid>", "<Grid>\n\t<!--<A>\n\t  <B />\n\t</A>-->\n</Grid>")]
    [InlineData(IndentStyle.Tab, "<Grid>\n  <!--<A>\n\t<B />\n  </A>-->\n</Grid>", "<Grid>\n\t<!--<A>\n\t  <B />\n\t</A>-->\n</Grid>")]
    public void CommentLinesUseIndentStyle(IndentStyle style, string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { IndentStyle = style }));
    }

    [Fact]
    public void CommentLinesUseTabWidth()
    {
        Assert.Equal(
            "<Grid>\n    <!-- a\n      b -->\n</Grid>",
            Format("<Grid>\n\t<!-- a\n\t\tb -->\n</Grid>", FormatterOptions.Default with { TabWidth = 2 }));
    }

    [Theory]
    [InlineData(EndOfLine.Lf, "\n")]
    [InlineData(EndOfLine.CrLf, "\r\n")]
    public void CommentLinesMoveWithConvertedLineBreaks(EndOfLine endOfLine, string lineBreak)
    {
        const string source = "<Grid>\r\n<!-- a\r\n     b\n     c\r-->\n</Grid>";

        Assert.Equal(
            "<Grid>\n    <!-- a\n         b\n         c\n    -->\n</Grid>".Replace("\n", lineBreak, StringComparison.Ordinal),
            Format(source, FormatterOptions.Default with { EndOfLine = endOfLine }));
    }

    [Fact]
    public void CommentLinesMoveWithSortedAttributes()
    {
        var options = FormatterOptions.Default with { CommentPadding = 1, SortAttributes = true, AttributeGroups = ["B", "*"] };

        Assert.Equal(
            "<Grid B=\"2\" A=\"1\">\n    <!-- x -->\n    <!--a\n        b-->\n</Grid>",
            Format("<Grid A=\"1\" B=\"2\">\n<!--x-->\n<!--a\n    b-->\n</Grid>", options));
    }

    [Fact]
    public void OnlyLineStartsAreEdited()
    {
        var result = XamlFormatter.Format("<Grid>\n<!-- a\n     b\n\n-->\n</Grid>", FormatterOptions.Default, TestContext.Current.CancellationToken);

        Assert.Equal([new TextEdit(6, 1, "\n    "), new TextEdit(14, 0, "    "), new TextEdit(22, 0, "    ")], result.Edits);
    }

    [Theory]
    [InlineData(true, "   b", 1, "", true)]
    [InlineData(true, "   b", 0, "\t", true)]
    [InlineData(false, "   b", 1, "", false)]
    [InlineData(true, "  c", 1, "", false)]
    [InlineData(true, "\n   b", 1, "\r\n", false)]
    [InlineData(true, "   y", 1, "", false)]
    [InlineData(true, "   z", 1, "", false)]
    public void SafetyCheckComparesCommentLines(bool indentComments, string text, int length, string replacement, bool expected)
    {
        const string source = "<Grid A=\"1\" B=\"2\">\n<!-- a\n   b  c -->\n<T>x\n   y</T>\n<T xml:space=\"preserve\"><!--\n   z --></T>\n</Grid>";
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var edits = new TextEdit[] { new(5, 12, " B=\"2\" A=\"1\""), new(source.IndexOf(text, StringComparison.Ordinal), length, replacement) };

        Assert.Equal(expected, XamlFormatter.IsSafe(source, edits, tokens, FormatterOptions.Default with { IndentComments = indentComments }, false, token));
    }

    [Theory]
    [InlineData(false, "\r\n   ", true)]
    [InlineData(false, "\r\n  ", false)]
    [InlineData(true, "\r\n  ", true)]
    public void SafetyCheckComparesCommentLinesWithConvertedLineBreaks(bool indentComments, string replacement, bool expected)
    {
        const string source = "<Grid>\n<!-- a\n   b -->\n</Grid>";
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var edits = new TextEdit[] { new(source.IndexOf("\n   b", StringComparison.Ordinal), 4, replacement) };
        var options = FormatterOptions.Default with { EndOfLine = EndOfLine.CrLf, IndentComments = indentComments };

        Assert.Equal(expected, XamlFormatter.IsSafe(source, edits, tokens, options, true, token));
    }

    private static string Format(string source, int? padding) =>
        Format(source, FormatterOptions.Default with { CommentPadding = padding });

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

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
    }

    private static string Format(string source, int? padding)
    {
        var options = FormatterOptions.Default with { CommentPadding = padding };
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

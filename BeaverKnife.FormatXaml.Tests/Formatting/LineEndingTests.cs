namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class LineEndingTests
{
    private const string CodeNamespace = "xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    [Theory]
    [InlineData("<Grid>\r\n    <Button />\r</Grid>\n", EndOfLine.Lf, "<Grid>\n    <Button />\n</Grid>\n")]
    [InlineData("<Grid>\n    <Button />\r</Grid>\r\n", EndOfLine.CrLf, "<Grid>\r\n    <Button />\r\n</Grid>\r\n")]
    [InlineData("<Grid Tag=\"a\r\nb\rc\nd\" />", EndOfLine.Lf, "<Grid Tag=\"a\nb\nc\nd\" />")]
    [InlineData("<Grid Tag=\"a\r\nb\rc\nd\" />", EndOfLine.CrLf, "<Grid Tag=\"a\r\nb\r\nc\r\nd\" />")]
    [InlineData("<Grid Tag=\"&#13;&#10;\" />", EndOfLine.Lf, "<Grid Tag=\"&#13;&#10;\" />")]
    [InlineData("<Grid A\r\n=\r\n\"1\">\r\n    <Button />\r\n</Grid\r\n>", EndOfLine.Lf, "<Grid A=\"1\">\n    <Button />\n</Grid>")]
    [InlineData("<!--a\r\nb-->\n<Grid />", EndOfLine.Lf, "<!--a\nb-->\n<Grid />")]
    [InlineData("<?pi a\r\nb?>\n<Grid />", EndOfLine.Lf, "<?pi a\nb?>\n<Grid />")]
    [InlineData("<TextBlock xml:space=\"preserve\">a\nb\rc</TextBlock>", EndOfLine.CrLf, "<TextBlock xml:space=\"preserve\">a\r\nb\r\nc</TextBlock>")]
    [InlineData("<Grid " + CodeNamespace + ">\n    <x:Code><![CDATA[a\rb]]></x:Code>\n</Grid>", EndOfLine.CrLf, "<Grid " + CodeNamespace + ">\r\n    <x:Code><![CDATA[a\r\nb]]></x:Code>\r\n</Grid>")]
    public void LineBreaksAreConverted(string source, EndOfLine endOfLine, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { EndOfLine = endOfLine }));
    }

    [Fact]
    public void LineBreaksAreKeptWithoutEndOfLine()
    {
        const string source = "<Grid Tag=\"a\rb\">\r\n    <Button />\r</Grid>\n";

        Assert.Equal(source, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData(EndOfLine.Lf, "<Grid>\n    <Button A=\"1\"\n            B=\"2\"\n            C=\"3\" />\n</Grid>")]
    [InlineData(EndOfLine.CrLf, "<Grid>\r\n    <Button A=\"1\"\r\n            B=\"2\"\r\n            C=\"3\" />\r\n</Grid>")]
    public void NewLineBreaksUseEndOfLine(EndOfLine endOfLine, string expected)
    {
        Assert.Equal(expected, Format("<Grid>\r<Button A=\"1\" B=\"2\" C=\"3\" /></Grid>", FormatterOptions.Default with { EndOfLine = endOfLine }));
    }

    [Theory]
    [InlineData("<Grid>\r\n    <C D=\"1\" E=\"2\" F=\"3\" />\r\n    <C />\n</Grid>", null, "<Grid>\r\n    <C D=\"1\"\r\n       E=\"2\"\r\n       F=\"3\" />\r\n    <C />\n</Grid>")]
    [InlineData("<Grid\r\n A=\"1\"\r\n B=\"2\"\r\n>\n    <C D=\"1\" E=\"2\" F=\"3\" G=\"4\" />\n</Grid>", null, "<Grid A=\"1\" B=\"2\">\n    <C D=\"1\"\r\n       E=\"2\"\r\n       F=\"3\"\r\n       G=\"4\" />\n</Grid>")]
    [InlineData("<Grid\r\n A=\"1\"\r\n B=\"2\">\n    <C D=\"1\" E=\"2\" F=\"3\" />\n</Grid>", null, "<Grid A=\"1\" B=\"2\">\n    <C D=\"1\"\n       E=\"2\"\n       F=\"3\" />\n</Grid>")]
    [InlineData("<Grid\r\n A=\"1\"\r\n B=\"2\"\r\n>\n    <C D=\"1\" E=\"2\" F=\"3\" />\n    <C />\n</Grid>", null, "<Grid A=\"1\" B=\"2\">\n    <C D=\"1\"\n       E=\"2\"\n       F=\"3\" />\n    <C />\n</Grid>")]
    [InlineData("<Grid\n A=\"1\"\n B=\"2\">\r    <C D=\"1\" E=\"2\" F=\"3\" />\r</Grid>", null, "<Grid A=\"1\" B=\"2\">\r    <C D=\"1\"\r       E=\"2\"\r       F=\"3\" />\r</Grid>")]
    [InlineData("<Grid\r\n A=\"1\"\r\n B=\"2\"><C />\n    <C />\n</Grid>", null, "<Grid A=\"1\" B=\"2\">\n    <C />\n    <C />\n</Grid>")]
    [InlineData("<Grid>\r\n\r\n\r\n\r\n\r\n    <C D=\"1\" E=\"2\" F=\"3\" />\n    <C />\n    <C />\n    <C />\n    <C />\n</Grid>", null, "<Grid>\r\n\r\n    <C D=\"1\"\n       E=\"2\"\n       F=\"3\" />\n    <C />\n    <C />\n    <C />\n    <C />\n</Grid>")]
    [InlineData("<Grid>\n    <C D=\"1\" E=\"2\" F=\"3\" />\n</Grid>\r\n\r\n\r\n", false, "<Grid>\n    <C D=\"1\"\n       E=\"2\"\n       F=\"3\" />\n</Grid>")]
    [InlineData("<Grid\r\n A=\"1\"\r\n B=\"2\">\n</Grid>", true, "<Grid A=\"1\" B=\"2\">\n</Grid>\n")]
    public void NewLineBreaksUseMostCommonLineBreak(string source, bool? insertFinalNewline, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { InsertFinalNewline = insertFinalNewline }));
    }

    [Fact]
    public void SortedAttributesAreConverted()
    {
        var options = FormatterOptions.Default with { EndOfLine = EndOfLine.Lf, SortAttributes = true, AttributeGroups = ["B", "*"] };

        Assert.Equal("<Grid B=\"x\ny\" A=\"1\" />", Format("<Grid A=\"1\" B=\"x\r\ny\" />", options));
    }

    [Theory]
    [InlineData("<Grid />", true, null, "<Grid />\n")]
    [InlineData("<Grid />  ", true, null, "<Grid />\n")]
    [InlineData("<Grid />\r\n<!--a-->", true, null, "<Grid />\r\n<!--a-->\r\n")]
    [InlineData("<Grid />\n\n  \n", true, null, "<Grid />\n")]
    [InlineData("<Grid />\r\n\n", true, null, "<Grid />\r\n")]
    [InlineData("<Grid />\r\n\n", true, EndOfLine.Lf, "<Grid />\n")]
    [InlineData("<Grid />", true, EndOfLine.CrLf, "<Grid />\r\n")]
    [InlineData("<Grid />\n \n", false, null, "<Grid />")]
    [InlineData("<Grid />\n<!--a-->\n", false, EndOfLine.CrLf, "<Grid />\r\n<!--a-->")]
    [InlineData("<Grid />\n\n", null, null, "<Grid />\n\n")]
    public void FinalNewlineIsNormalized(string source, bool? insert, EndOfLine? endOfLine, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { InsertFinalNewline = insert, EndOfLine = endOfLine }));
    }

    [Theory]
    [InlineData("\n    ", true)]
    [InlineData("\r\n    ", false)]
    [InlineData("\r    ", false)]
    public void SafetyCheckRejectsOtherLineBreaks(string replacement, bool expected)
    {
        const string source = "<Grid> <Button /></Grid>";
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var options = FormatterOptions.Default with { EndOfLine = EndOfLine.Lf };

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(6, 1, replacement)], tokens, options, false, token));
    }

    [Theory]
    [InlineData("\n", true)]
    [InlineData("\n\n", false)]
    [InlineData(" ", false)]
    public void SafetyCheckComparesConvertedLineBreaks(string replacement, bool expected)
    {
        const string source = "<Grid Tag=\"a\r\nb\" />";
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var options = FormatterOptions.Default with { EndOfLine = EndOfLine.Lf };

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(source.IndexOf('\r', StringComparison.Ordinal), 2, replacement)], tokens, options, true, token));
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

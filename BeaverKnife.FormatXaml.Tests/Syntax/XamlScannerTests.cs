namespace BeaverKnife.FormatXaml.Core.Syntax;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed class XamlScannerTests
{
    [Fact]
    public void AllTokenKindsAreScannedWithoutGaps()
    {
        const string source = "<?xml version=\"1.0\"?>\r\n<!-- c -->\r\n<Grid xmlns=\"urn:a\">\r\n  <?pi data?>\r\n  <![CDATA[<x>]]>\r\n  <Label />text</Grid>\r\n";

        var tokens = Scan(source);

        Assert.Equal(
            [
                XamlTokenKind.ProcessingInstruction, XamlTokenKind.Text, XamlTokenKind.Comment, XamlTokenKind.Text,
                XamlTokenKind.StartTag, XamlTokenKind.Text, XamlTokenKind.ProcessingInstruction, XamlTokenKind.Text,
                XamlTokenKind.CData, XamlTokenKind.Text, XamlTokenKind.StartTag, XamlTokenKind.Text, XamlTokenKind.EndTag,
                XamlTokenKind.Text
            ],
            tokens.Select(static x => x.Kind));
        Assert.Equal(source, string.Concat(tokens.Select(x => Text(source, x.Range))));
    }

    [Fact]
    public void StartTagRangesArePreserved()
    {
        const string source = "<Button\r\n    x:Name = 'a'\tText=\"b\" />";

        var tag = Assert.Single(Scan(source));

        Assert.Equal(XamlTokenKind.StartTag, tag.Kind);
        Assert.True(tag.IsEmptyElement);
        Assert.Equal("Button", Text(source, tag.Name));
        Assert.Equal(["x:Name", "Text"], tag.Attributes.Select(x => Text(source, x.Name)));
        Assert.Equal(["'a'", "\"b\""], tag.Attributes.Select(x => Text(source, x.Value)));
        Assert.Equal("x:Name = 'a'", Text(source, tag.Attributes[0].Range));
    }

    [Fact]
    public void DelimitersInsideValuesDoNotEndTag()
    {
        const string source = "<Label Text=\"a > b /> {c, d}\" Tag='\"x\"' Data=\"line1\r\nline2\">x</Label>";

        var tag = Scan(source)[0];

        Assert.False(tag.IsEmptyElement);
        Assert.Equal(["\"a > b /> {c, d}\"", "'\"x\"'", "\"line1\r\nline2\""], tag.Attributes.Select(x => Text(source, x.Value)));
        Assert.Equal(source.IndexOf('>', source.IndexOf("line2", StringComparison.Ordinal)) + 1, tag.Range.End);
    }

    [Fact]
    public void XmlSpacePreserveProtectsSubtree()
    {
        const string source = "<Grid><TextBlock xml:space=\"preserve\"><Run  A=\"1\" /></TextBlock><Label /></Grid>";

        var tokens = Scan(source);

        Assert.Equal(
            [("Grid", false), ("TextBlock", true), ("Run", true), ("TextBlock", true), ("Label", false), ("Grid", false)],
            tokens.Select(x => (Text(source, x.Name), x.IsProtected)));
    }

    [Fact]
    public void XmlSpaceDefaultDoesNotProtect()
    {
        const string source = "<Grid xml:space=\"default\"><Label /></Grid>";

        Assert.All(Scan(source), static x => Assert.False(x.IsProtected));
    }

    [Theory]
    [InlineData("<Window xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><x:Code><![CDATA[ if (a < b) { } ]]></x:Code><Grid /></Window>")]
    [InlineData("<Window xmlns:xx=\"http://schemas.microsoft.com/winfx/2009/xaml\"><xx:Code><![CDATA[ x ]]></xx:Code><Grid /></Window>")]
    [InlineData("<ContentPage><x:Code><![CDATA[ x ]]></x:Code><Grid /></ContentPage>")]
    [InlineData("<ContentPage><y:Code><![CDATA[ x ]]></y:Code><Grid /></ContentPage>")]
    public void XamlCodeIsProtected(string source)
    {
        Assert.Equal(
            [false, true, true, true, false, false],
            Scan(source).Select(static x => x.IsProtected));
    }

    [Fact]
    public void CodeInOtherNamespaceIsNotProtected()
    {
        const string source = "<Window xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" xmlns:local=\"clr-namespace:App\"><local:Code /><Code xmlns:x=\"urn:other\" /></Window>";

        Assert.All(Scan(source), static x => Assert.False(x.IsProtected));
    }

    [Fact]
    public void NamespaceScopeEndsWithElement()
    {
        const string source = "<Window><Grid xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" /><x:Code xmlns:x=\"urn:other\" /></Window>";

        Assert.All(Scan(source), static x => Assert.False(x.IsProtected));
    }

    [Theory]
    [InlineData("<Grid><!-- @formatter:off --><A /><!-- @formatter:on --><B /></Grid>", "<A />")]
    [InlineData("<Grid><P><!-- @formatter:off --><A /></P><B /><!-- @formatter:on --><C /></Grid>", "<A />|</P>|<B />")]
    [InlineData("<Grid><!-- @formatter:off --><P><!-- @formatter:on --><A /></P></Grid>", "<P>")]
    [InlineData("<Grid><!-- @formatter:off -->\n<A />text<![CDATA[x]]><?pi?><!--c-->\n<!-- @formatter:on -->\n</Grid>", "\n|<A />|text|<![CDATA[x]]>|<?pi?>|<!--c-->")]
    [InlineData("<Grid><!-- @formatter:off -->text\n<!-- @formatter:on --></Grid>", "text\n")]
    [InlineData("<Grid><!-- @formatter:off -->\n<!-- @formatter:on --></Grid>", "")]
    [InlineData("<Grid><!-- @formatter:off --><A /><!-- @formatter:off --><!-- @formatter:on --><B /><!-- @formatter:on --><C /></Grid>", "<A />|<!-- @formatter:off -->")]
    [InlineData("<Grid><!-- @formatter:on --><A /></Grid>", "")]
    [InlineData("<Grid><![CDATA[<!-- @formatter:off -->]]><A /></Grid>", "")]
    [InlineData("<!-- @formatter:off --><Grid>\n</Grid>\n", "<Grid>|\n|</Grid>")]
    public void TokensBetweenFormatterCommentsAreExcluded(string source, string expected)
    {
        Assert.Equal(expected, string.Join('|', Scan(source).Where(static x => x.IsExcluded).Select(x => Text(source, x.Range))));
    }

    [Theory]
    [InlineData(" @formatter:off ", true)]
    [InlineData("@formatter:off", true)]
    [InlineData("  @formatter:off", true)]
    [InlineData("\t@formatter:off\t", true)]
    [InlineData("\r\n    @formatter:off\r\n    aligned by hand\r\n", true)]
    [InlineData(" @formatter:off aligned by hand ", true)]
    [InlineData(" @formatter:off: aligned by hand ", true)]
    [InlineData(" @formatter:off - aligned by hand ", true)]
    [InlineData(" @formatter:off\uFF08table\uFF09 ", true)]
    [InlineData(" @formatter:offset ", false)]
    [InlineData(" @formatter:off1 ", false)]
    [InlineData(" @formatter:off_ ", false)]
    [InlineData(" @formatter:of ", false)]
    [InlineData(" @formatter: off ", false)]
    [InlineData(" @Formatter:Off ", false)]
    [InlineData(" formatter:off ", false)]
    [InlineData(" See @formatter:off ", false)]
    [InlineData(" @formatter:on ", false)]
    public void FormatterOffIsRecognized(string comment, bool expected)
    {
        Assert.Equal(expected, Scan("<Grid><!--" + comment + "--><A /></Grid>")[2].IsExcluded);
    }

    [Theory]
    [InlineData(" @formatter:on ", true)]
    [InlineData("@formatter:on", true)]
    [InlineData("\n    @formatter:on\n    end\n", true)]
    [InlineData(" @formatter:on: end ", true)]
    [InlineData(" @formatter:one ", false)]
    [InlineData(" @formatter:on_ ", false)]
    [InlineData(" @Formatter:On ", false)]
    [InlineData(" See @formatter:on ", false)]
    [InlineData(" @formatter:off ", false)]
    public void FormatterOnIsRecognized(string comment, bool expected)
    {
        Assert.Equal(!expected, Scan("<!-- @formatter:off --><Grid><!--" + comment + "--><A /></Grid>")[3].IsExcluded);
    }

    [Fact]
    public void ExcludedElementsDoNotProtectSubtree()
    {
        const string source = "<Grid><!-- @formatter:off --><A><B xml:space=\"preserve\"><!-- @formatter:on --><C /></B><D /></A></Grid>";

        var tokens = Scan(source).Where(static x => x.Kind is XamlTokenKind.StartTag or XamlTokenKind.EndTag);

        Assert.Equal(
            [
                ("<Grid>", false, false), ("<A>", false, true), ("<B xml:space=\"preserve\">", true, true), ("<C />", true, false),
                ("</B>", true, false), ("<D />", false, false), ("</A>", false, false), ("</Grid>", false, false)
            ],
            tokens.Select(x => (Text(source, x.Range), x.IsPreserved, x.IsExcluded)));
    }

    [Fact]
    public void DepthLimitIsReported()
    {
        var source = string.Concat(Enumerable.Repeat("<a>", XamlScanner.MaxDepth + 1)) + string.Concat(Enumerable.Repeat("</a>", XamlScanner.MaxDepth + 1));

        var diagnostic = XamlScanner.Scan(source, CancellationToken.None).Diagnostic;

        Assert.NotNull(diagnostic);
        Assert.Equal(DiagnosticCodes.LimitExceeded, diagnostic.Code);
        Assert.Equal(XamlScanner.MaxDepth * 3, diagnostic.Offset);
    }

    [Fact]
    public void MaximumDepthIsAccepted()
    {
        var source = string.Concat(Enumerable.Repeat("<a>", XamlScanner.MaxDepth)) + string.Concat(Enumerable.Repeat("</a>", XamlScanner.MaxDepth));

        Assert.Null(XamlScanner.Scan(source, CancellationToken.None).Diagnostic);
    }

    [Fact]
    public void CanceledScanThrows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => XamlScanner.Scan("<Grid />", cts.Token));
    }

    private static XamlToken[] Scan(string source)
    {
        var result = XamlScanner.Scan(source, CancellationToken.None);
        Assert.Null(result.Diagnostic);
        return result.Tokens.ToArray();
    }

    private static string Text(string source, TextRange range) => source.Substring(range.Offset, range.Length);
}

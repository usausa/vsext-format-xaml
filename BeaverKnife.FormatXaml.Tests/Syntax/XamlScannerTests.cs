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
    [InlineData("<Window xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"><x:Code><![CDATA[ if (a < b) { } ]]></x:Code><Grid /></Window>", XamlDialect.Xml)]
    [InlineData("<Window xmlns:xx=\"http://schemas.microsoft.com/winfx/2009/xaml\"><xx:Code><![CDATA[ x ]]></xx:Code><Grid /></Window>", XamlDialect.Xml)]
    [InlineData("<ContentPage><x:Code><![CDATA[ x ]]></x:Code><Grid /></ContentPage>", XamlDialect.Maui11)]
    public void XamlCodeIsProtected(string source, XamlDialect dialect)
    {
        var tokens = XamlScanner.Scan(source, dialect, CancellationToken.None).Tokens.ToArray();

        Assert.Equal(
            [false, true, true, true, false, false],
            tokens.Select(static x => x.IsProtected));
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

    [Fact]
    public void DepthLimitIsReported()
    {
        var source = string.Concat(Enumerable.Repeat("<a>", XamlScanner.MaxDepth + 1)) + string.Concat(Enumerable.Repeat("</a>", XamlScanner.MaxDepth + 1));

        var diagnostic = XamlScanner.Scan(source, XamlDialect.Xml, CancellationToken.None).Diagnostic;

        Assert.NotNull(diagnostic);
        Assert.Equal(DiagnosticCodes.LimitExceeded, diagnostic.Code);
        Assert.Equal(XamlScanner.MaxDepth * 3, diagnostic.Offset);
    }

    [Fact]
    public void MaximumDepthIsAccepted()
    {
        var source = string.Concat(Enumerable.Repeat("<a>", XamlScanner.MaxDepth)) + string.Concat(Enumerable.Repeat("</a>", XamlScanner.MaxDepth));

        Assert.Null(XamlScanner.Scan(source, XamlDialect.Xml, CancellationToken.None).Diagnostic);
    }

    [Fact]
    public void CanceledScanThrows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => XamlScanner.Scan("<Grid />", XamlDialect.Xml, cts.Token));
    }

    private static XamlToken[] Scan(string source)
    {
        var result = XamlScanner.Scan(source, XamlDialect.Xml, CancellationToken.None);
        Assert.Null(result.Diagnostic);
        return result.Tokens.ToArray();
    }

    private static string Text(string source, TextRange range) => source.Substring(range.Offset, range.Length);
}

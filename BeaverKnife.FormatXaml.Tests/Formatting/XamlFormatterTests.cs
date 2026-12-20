namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class XamlFormatterTests
{
    [Fact]
    public void ValidInputSucceedsWithoutEdits()
    {
        var result = XamlFormatter.Format("<ContentPage x:Class=\"Example.MainPage\" />", FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.Empty(result.Edits);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void InvalidInputReturnsDiagnosticWithoutEdits()
    {
        const string source = "<ContentPage>\r\n  <Label>\r\n</ContentPage>";

        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.InvalidInput, result.Status);
        Assert.Empty(result.Edits);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidStructure, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(3, diagnostic.Line);
        Assert.Equal(3, diagnostic.Column);
        Assert.Equal(source.IndexOf("ContentPage>", 2, StringComparison.Ordinal), diagnostic.Offset);
    }

    [Fact]
    public void DocumentTypeDefinitionIsUnsupported()
    {
        const string source = "<?xml version=\"1.0\"?>\r\n<!DOCTYPE ContentPage [<!ENTITY e \"x\">]>\r\n<ContentPage />";

        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.UnsupportedInput, result.Status);
        Assert.Empty(result.Edits);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.UnsupportedInput, diagnostic.Code);
        Assert.Equal(2, diagnostic.Line);
        Assert.Equal(1, diagnostic.Column);
        Assert.Equal(23, diagnostic.Offset);
    }

    [Fact]
    public void CanceledRequestThrows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default, cts.Token));
    }

    [Theory]
    [InlineData("<ContentPage x:Class=\"A.MainPage\"   Title=\"T\" />", "<ContentPage x:Class=\"A.MainPage\" Title=\"T\" />")]
    [InlineData("<Grid><controls:TagView x:DataType=\"Tag\"/></Grid>", "<Grid>\n    <controls:TagView x:DataType=\"Tag\" />\n</Grid>")]
    [InlineData("<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" x:Class=\"A.MainWindow\"  Title=\"T\" />", "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"\n        x:Class=\"A.MainWindow\"\n        Title=\"T\" />")]
    public void UndeclaredPrefixesAreFormatted(string source, string expected)
    {
        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.Equal(expected, TextEdits.Apply(source, result.Edits));
    }

    [Theory]
    [InlineData("<Label x:Name=\"A\" x:Name=\"B\" />")]
    [InlineData("<x:Code></y:Code>")]
    [InlineData("<a:b:c />")]
    [InlineData("<Grid xmlns:a=\"\" a:Tag=\"1\" />")]
    [InlineData("<Label Text=\"a && b\" />")]
    public void InvalidXmlWithUndeclaredPrefixesIsInvalidStructure(string source)
    {
        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.InvalidInput, result.Status);
        Assert.Equal(DiagnosticCodes.InvalidStructure, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void TooLongSourceExceedsLimit()
    {
        var source = new string(' ', XamlFormatter.MaxSourceLength + 1);

        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.LimitExceeded, result.Status);
        Assert.Equal(DiagnosticCodes.LimitExceeded, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void TooDeepSourceExceedsLimit()
    {
        var depth = XamlScanner.MaxDepth + 1;
        var source = string.Concat(Enumerable.Repeat("<a>", depth)) + string.Concat(Enumerable.Repeat("</a>", depth));

        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.LimitExceeded, result.Status);
        Assert.Empty(result.Edits);
    }
}

namespace VSExtensions.FormatXaml.Core.Formatting;

using VSExtensions.FormatXaml.Core.Diagnostics;
using VSExtensions.FormatXaml.Core.Options;
using VSExtensions.FormatXaml.Core.Syntax;

public sealed class XamlFormatterTests
{
    private static readonly FormatterOptions Maui11Options = FormatterOptions.Default with { Dialect = XamlDialect.Maui11 };

    [Fact]
    public void ValidInputSucceedsWithoutEdits()
    {
        var result = XamlFormatter.Format("<ContentPage x:Class=\"Example.MainPage\" />", Maui11Options, CancellationToken.None);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.Empty(result.Edits);
        Assert.Empty(result.Diagnostics);
    }

    [Fact]
    public void InvalidInputReturnsDiagnosticWithoutEdits()
    {
        const string source = "<ContentPage>\r\n  <Label>\r\n</ContentPage>";

        var result = XamlFormatter.Format(source, Maui11Options, CancellationToken.None);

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

    [Fact]
    public void ImplicitNamespacesWithAutoDialectRequireDialect()
    {
        const string source = "<ContentPage x:Class=\"Example.MainPage\" />";

        var result = XamlFormatter.Format(source, FormatterOptions.Default, CancellationToken.None);

        Assert.Equal(FormatStatus.InvalidInput, result.Status);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.DialectRequired, diagnostic.Code);
        Assert.Contains("maui11", diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal(1, diagnostic.Line);
    }

    [Fact]
    public void UndeclaredPrefixWithAutoDialectIsInvalidStructure()
    {
        var result = XamlFormatter.Format("<Grid local:Tag=\"a\" />", FormatterOptions.Default, CancellationToken.None);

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

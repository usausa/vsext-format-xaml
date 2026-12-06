namespace VSExtensions.FormatXaml.Core.Syntax;

using VSExtensions.FormatXaml.Core.Diagnostics;

public sealed record XamlScanResult(IReadOnlyList<XamlToken> Tokens, Diagnostic? Diagnostic);

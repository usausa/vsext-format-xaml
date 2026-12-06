namespace BeaverKnife.FormatXaml.Core.Syntax;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed record XamlScanResult(IReadOnlyList<XamlToken> Tokens, Diagnostic? Diagnostic);

namespace BeaverKnife.FormatXaml.Core.Syntax;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed record XamlScanResult(ReadOnlyMemory<XamlToken> Tokens, Diagnostic? Diagnostic);

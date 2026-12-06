namespace VSExtensions.FormatXaml.Core.Diagnostics;

public sealed record Diagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message,
    int? Line,
    int? Column,
    int? Offset,
    int? Length)
{
    public DiagnosticLocation? Location { get; init; }
}

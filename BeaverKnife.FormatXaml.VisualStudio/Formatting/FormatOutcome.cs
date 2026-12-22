namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed record FormatOutcome(FormatOutcomeKind Kind, int EditCount, string? Message, IReadOnlyList<Diagnostic> Diagnostics)
{
    public static FormatOutcome Unchanged { get; } = new(FormatOutcomeKind.Unchanged, 0, null, []);

    public bool LeftUnsaved { get; init; }

    public static FormatOutcome Formatted(int editCount) => new(FormatOutcomeKind.Formatted, editCount, null, []);

    public static FormatOutcome Skipped(string message) => new(FormatOutcomeKind.Skipped, 0, message, []);

    public static FormatOutcome Failed(IReadOnlyList<Diagnostic> diagnostics) => new(FormatOutcomeKind.Failed, 0, null, diagnostics);

    public static FormatOutcome Failed(string code, string message) =>
        Failed([new Diagnostic(code, DiagnosticSeverity.Error, message, null, null, null, null)]);
}

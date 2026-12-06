namespace VSExtensions.FormatXaml.Core.Formatting;

using VSExtensions.FormatXaml.Core.Diagnostics;

public sealed record FormatResult(
    FormatStatus Status,
    IReadOnlyList<TextEdit> Edits,
    IReadOnlyList<Diagnostic> Diagnostics);

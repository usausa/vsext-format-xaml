namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed record FormatResult(
    FormatStatus Status,
    IReadOnlyList<TextEdit> Edits,
    IReadOnlyList<Diagnostic> Diagnostics);

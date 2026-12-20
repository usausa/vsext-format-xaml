namespace BeaverKnife.FormatXaml.Tools.Reports;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;

internal sealed record FileResult(
    string Path,
    FileStatus Status,
    string? SourceTextHash,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<TextEdit> Edits)
{
    public string? Source { get; init; }

    public bool SourceHasUtf8Bom { get; init; }

    public ReadOnlyMemory<byte>? Content { get; init; }
}

namespace BeaverKnife.FormatXaml.Core.Files;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

public sealed record FileFormatResult(
    FileFormatStatus Status,
    IReadOnlyList<TextEdit> Edits,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public SourceDocument? Source { get; init; }

    public FileEncoding? OutputEncoding { get; init; }

    public ReadOnlyMemory<byte>? Content { get; init; }
}

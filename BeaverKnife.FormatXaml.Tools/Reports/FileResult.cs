namespace BeaverKnife.FormatXaml.Tools.Reports;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed record FileResult(
    string Path,
    XamlDialect? Dialect,
    FileStatus Status,
    string? SourceTextHash,
    IReadOnlyList<Diagnostic> Diagnostics,
    IReadOnlyList<TextEdit> Edits)
{
    public string? Source { get; init; }

    public bool SourceHasUtf8Bom { get; init; }

    public ReadOnlyMemory<byte>? Content { get; init; }
}

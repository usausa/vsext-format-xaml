namespace BeaverKnife.FormatXaml.Tools.Reports;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal sealed record CliResult(string Command, IReadOnlyList<FileResult> Files, IReadOnlyList<Diagnostic> Diagnostics)
{
    public bool IsCanceled => Diagnostics.Any(static x => x.Code == DiagnosticCodes.Canceled);

    public bool HasErrors =>
        Files.Any(static x => x.Status == FileStatus.Error) ||
        Diagnostics.Any(static x => x.Severity == DiagnosticSeverity.Error);

    public int Count(FileStatus status) => Files.Count(x => x.Status == status);
}

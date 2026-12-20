namespace BeaverKnife.FormatXaml.Tools.Commands;

internal sealed record FormatRequest(
    string Command,
    IReadOnlyList<string> Paths,
    FormatOutput Output,
    IReadOnlyList<string> Excludes,
    string? StdinFileName,
    bool IncludeTextHash);

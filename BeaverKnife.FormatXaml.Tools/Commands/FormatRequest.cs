namespace BeaverKnife.FormatXaml.Tools.Commands;

internal sealed record FormatRequest(
    string Command,
    IReadOnlyList<string> Paths,
    FormatOutput Output,
    string? Dialect,
    IReadOnlyList<string> Excludes,
    string? StdinFileName,
    bool IncludeTextHash);

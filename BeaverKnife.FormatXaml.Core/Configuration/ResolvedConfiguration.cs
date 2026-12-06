namespace BeaverKnife.FormatXaml.Core.Configuration;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;

public sealed record ResolvedConfiguration(
    FormatterOptions? Options,
    IReadOnlyList<ResolvedValue> Values,
    IReadOnlyList<Diagnostic> Diagnostics)
{
    public string? ConfigurationPath { get; init; }

    public IReadOnlyList<string> Exclude { get; init; } = [];

    public bool IsExcluded { get; init; }
}

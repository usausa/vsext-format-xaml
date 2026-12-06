namespace BeaverKnife.FormatXaml.Core.Fixtures;

using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

internal sealed record FixtureSettings
{
    public FormatterOptions? Options { get; init; }

    public FormatStatus Status { get; init; } = FormatStatus.Success;

    public IReadOnlyList<string> Diagnostics { get; init; } = [];
}

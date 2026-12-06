namespace VSExtensions.FormatXaml.Core.Fixtures;

using VSExtensions.FormatXaml.Core.Formatting;
using VSExtensions.FormatXaml.Core.Options;

internal sealed record FixtureSettings
{
    public FormatterOptions? Options { get; init; }

    public FormatStatus Status { get; init; } = FormatStatus.Success;

    public IReadOnlyList<string> Diagnostics { get; init; } = [];
}

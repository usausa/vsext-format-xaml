namespace BeaverKnife.FormatXaml.Core.Configuration;

public sealed record ResolvedValue(string Key, string Value, OptionOrigin Origin, string? Path, int? Line)
{
    public OptionValueKind Kind { get; init; }

    public IReadOnlyList<string>? Items { get; init; }
}

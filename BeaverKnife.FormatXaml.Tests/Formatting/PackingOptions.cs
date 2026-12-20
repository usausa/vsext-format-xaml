namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

internal static class PackingOptions
{
    public static FormatterOptions Default { get; } = FormatterOptions.Default with
    {
        MaxAttributesPerLine = 1,
        FillFirstLine = false,
        SeparateAttributeGroups = false,
        SeparateCatchAllAttributes = false
    };
}

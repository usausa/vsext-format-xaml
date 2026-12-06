namespace VSExtensions.FormatXaml.Core.Options;

using VSExtensions.FormatXaml.Core.Syntax;

public sealed record FormatterOptions
{
    public static FormatterOptions Default { get; } = new();

    public XamlDialect Dialect { get; init; } = XamlDialect.Auto;

    public WrapMode WrapMode { get; init; } = WrapMode.Attributes;

    public int MaxAttributesOnOneLine { get; init; } = 2;

    public int? MaxAttributesPerLine { get; init; } = 1;

    public bool FirstAttributeOnSameLine { get; init; } = true;

    public IndentStyle IndentStyle { get; init; } = IndentStyle.Space;

    public int IndentSize { get; init; } = 4;

    public int TabWidth { get; init; } = 4;
}

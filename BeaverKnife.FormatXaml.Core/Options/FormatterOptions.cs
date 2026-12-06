namespace BeaverKnife.FormatXaml.Core.Options;

using BeaverKnife.FormatXaml.Core.Syntax;

public sealed record FormatterOptions
{
    public static FormatterOptions Default { get; } = new();

    public XamlDialect Dialect { get; init; } = XamlDialect.Auto;

    public WrapMode WrapMode { get; init; } = WrapMode.Attributes;

    public int MaxAttributesOnOneLine { get; init; } = 2;

    public int? MaxAttributesPerLine { get; init; } = 1;

    public bool FirstAttributeOnSameLine { get; init; } = true;

    public bool FillFirstLine { get; init; }

    public AttributeIndent AttributeIndent { get; init; } = AttributeIndent.Align;

    public IReadOnlyList<string> NoWrapElements { get; init; } = [];

    public bool SeparateAttributeGroups { get; init; }

    public IReadOnlyList<string> AttributeGroups { get; init; } = [];

    public bool SortAttributes { get; init; }

    public bool SortAttributesByName { get; init; }

    public int? MaxLineLength { get; init; }

    public bool ClosingBracketOnNewLine { get; init; }

    public bool SpaceBeforeClosingSlash { get; init; } = true;

    public IndentStyle IndentStyle { get; init; } = IndentStyle.Space;

    public int IndentSize { get; init; } = 4;

    public int TabWidth { get; init; } = 4;
}

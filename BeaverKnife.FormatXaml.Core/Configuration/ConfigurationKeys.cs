namespace BeaverKnife.FormatXaml.Core.Configuration;

public static class ConfigurationKeys
{
    public const string FileName = ".format-xaml.json";

    public const string Schema = "$schema";

    public const string IndentStyle = "indentStyle";

    public const string IndentSize = "indentSize";

    public const string TabWidth = "tabWidth";

    public const string WrapMode = "wrapMode";

    public const string MaxAttributesOnOneLine = "maxAttributesOnOneLine";

    public const string MaxAttributesPerLine = "maxAttributesPerLine";

    public const string FirstAttributeOnSameLine = "firstAttributeOnSameLine";

    public const string AttributeIndent = "attributeIndent";

    public const string Dialect = "dialect";

    public const string Exclude = "exclude";

    public static IReadOnlyList<string> All { get; } =
    [
        IndentStyle,
        IndentSize,
        TabWidth,
        WrapMode,
        MaxAttributesOnOneLine,
        MaxAttributesPerLine,
        FirstAttributeOnSameLine,
        AttributeIndent,
        Dialect
    ];
}

namespace VSExtensions.FormatXaml.Core.Configuration;

public static class EditorConfigKeys
{
    public const string Prefix = "xaml_formatter_";

    public const string IndentStyle = "indent_style";

    public const string IndentSize = "indent_size";

    public const string TabWidth = "tab_width";

    public const string WrapMode = Prefix + "wrap_mode";

    public const string MaxAttributesOnOneLine = Prefix + "max_attributes_on_one_line";

    public const string MaxAttributesPerLine = Prefix + "max_attributes_per_line";

    public const string FirstAttributeOnSameLine = Prefix + "first_attribute_on_same_line";

    public const string Dialect = Prefix + "dialect";

    public static IReadOnlyList<string> All { get; } =
    [
        IndentStyle,
        IndentSize,
        TabWidth,
        WrapMode,
        MaxAttributesOnOneLine,
        MaxAttributesPerLine,
        FirstAttributeOnSameLine,
        Dialect
    ];
}

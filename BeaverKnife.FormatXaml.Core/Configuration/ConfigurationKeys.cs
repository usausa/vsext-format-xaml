namespace BeaverKnife.FormatXaml.Core.Configuration;

public static class ConfigurationKeys
{
    public const string FileName = ".format-xaml.json";

    public const string Schema = "$schema";

    public const string IndentStyle = "indentStyle";

    public const string IndentSize = "indentSize";

    public const string TabWidth = "tabWidth";

    public const string EndOfLine = "endOfLine";

    public const string Encoding = "encoding";

    public const string InsertFinalNewline = "insertFinalNewline";

    public const string IndentElements = "indentElements";

    public const string BreakElements = "breakElements";

    public const string InlineElements = "inlineElements";

    public const string MaxBlankLines = "maxBlankLines";

    public const string TrimBlankLines = "trimBlankLines";

    public const string WrapMode = "wrapMode";

    public const string MaxAttributesOnOneLine = "maxAttributesOnOneLine";

    public const string MaxAttributesPerLine = "maxAttributesPerLine";

    public const string FirstAttributeOnSameLine = "firstAttributeOnSameLine";

    public const string FillFirstLine = "fillFirstLine";

    public const string AttributeIndent = "attributeIndent";

    public const string MaxLineLength = "maxLineLength";

    public const string WrapLongElements = "wrapLongElements";

    public const string SeparateMarkupExtensions = "separateMarkupExtensions";

    public const string NoWrapElements = "noWrapElements";

    public const string RootElementWrap = "rootElementWrap";

    public const string AttributeGroups = "attributeGroups";

    public const string SeparateAttributeGroups = "separateAttributeGroups";

    public const string SeparateCatchAllAttributes = "separateCatchAllAttributes";

    public const string SortAttributes = "sortAttributes";

    public const string SortAttributesByName = "sortAttributesByName";

    public const string FirstLineAttributes = "firstLineAttributes";

    public const string ClosingBracketOnNewLine = "closingBracketOnNewLine";

    public const string SpaceBeforeClosingSlash = "spaceBeforeClosingSlash";

    public const string CollapseEmptyElements = "collapseEmptyElements";

    public const string SortGridChildren = "sortGridChildren";

    public const string SortSetters = "sortSetters";

    public const string VisualStatesBeforeContent = "visualStatesBeforeContent";

    public const string FormatMarkupExtensions = "formatMarkupExtensions";

    public const string WrapMarkupExtensions = "wrapMarkupExtensions";

    public const string NoWrapMarkupExtensions = "noWrapMarkupExtensions";

    public const string ThicknessAttributes = "thicknessAttributes";

    public const string CommentPadding = "commentPadding";

    public const string IndentComments = "indentComments";

    public const string Exclude = "exclude";

    public static IReadOnlyList<string> All { get; } =
    [
        IndentStyle,
        IndentSize,
        TabWidth,
        EndOfLine,
        Encoding,
        InsertFinalNewline,
        IndentElements,
        BreakElements,
        InlineElements,
        MaxBlankLines,
        TrimBlankLines,
        WrapMode,
        MaxAttributesOnOneLine,
        MaxAttributesPerLine,
        FirstAttributeOnSameLine,
        FillFirstLine,
        AttributeIndent,
        MaxLineLength,
        WrapLongElements,
        SeparateMarkupExtensions,
        NoWrapElements,
        RootElementWrap,
        AttributeGroups,
        SeparateAttributeGroups,
        SeparateCatchAllAttributes,
        SortAttributes,
        SortAttributesByName,
        FirstLineAttributes,
        ClosingBracketOnNewLine,
        SpaceBeforeClosingSlash,
        CollapseEmptyElements,
        SortGridChildren,
        SortSetters,
        VisualStatesBeforeContent,
        FormatMarkupExtensions,
        WrapMarkupExtensions,
        NoWrapMarkupExtensions,
        ThicknessAttributes,
        CommentPadding,
        IndentComments
    ];
}

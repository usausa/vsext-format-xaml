namespace BeaverKnife.FormatXaml.Core.Options;

public sealed record FormatterOptions
{
    public const int MaxSpaceCount = 100;

    public static IReadOnlyList<string> DefaultInlineElements { get; } =
    [
        "TextBlock",
        "RichTextBlock",
        "SelectableTextBlock",
        "AccessText",
        "Paragraph",
        "Span",
        "Run",
        "Bold",
        "Italic",
        "Underline",
        "Hyperlink",
        "InlineUIContainer",
        "AnchoredBlock"
    ];

    public static IReadOnlyList<string> DefaultNoWrapMarkupExtensions { get; } = ["Binding"];

    public static FormatterOptions Default { get; } = new();

    public bool IndentElements { get; init; } = true;

    public bool BreakElements { get; init; } = true;

    public IReadOnlyList<string> InlineElements { get; init; } = DefaultInlineElements;

    public int? MaxBlankLines { get; init; } = 1;

    public TrimBlankLines TrimBlankLines { get; init; }

    public WrapMode WrapMode { get; init; } = WrapMode.Attributes;

    public int MaxAttributesOnOneLine { get; init; } = 2;

    public int? MaxAttributesPerLine { get; init; }

    public bool FirstAttributeOnSameLine { get; init; } = true;

    public bool FillFirstLine { get; init; } = true;

    public IReadOnlyList<string> FirstLineAttributes { get; init; } = [];

    public AttributeIndent AttributeIndent { get; init; } = AttributeIndent.Align;

    public IReadOnlyList<string> NoWrapElements { get; init; } = [];

    public RootElementWrap RootElementWrap { get; init; }

    public bool SeparateMarkupExtensions { get; init; }

    public bool SeparateAttributeGroups { get; init; } = true;

    public bool SeparateCatchAllAttributes { get; init; } = true;

    public IReadOnlyList<string> AttributeGroups { get; init; } = [];

    public bool SortAttributes { get; init; }

    public bool SortAttributesByName { get; init; }

    public int? MaxLineLength { get; init; }

    public bool WrapLongElements { get; init; }

    public bool ClosingBracketOnNewLine { get; init; }

    public bool SpaceBeforeClosingSlash { get; init; } = true;

    public CollapseEmptyElements CollapseEmptyElements { get; init; } = CollapseEmptyElements.Empty;

    public bool SortGridChildren { get; init; }

    public bool SortSetters { get; init; }

    public bool VisualStatesBeforeContent { get; init; }

    public bool FormatMarkupExtensions { get; init; }

    public MarkupExtensionWrap WrapMarkupExtensions { get; init; }

    public IReadOnlyList<string> NoWrapMarkupExtensions { get; init; } = DefaultNoWrapMarkupExtensions;

    public IReadOnlyList<string> ThicknessAttributes { get; init; } = [];

    public int? CommentPadding { get; init; }

    public bool IndentComments { get; init; } = true;

    public EndOfLine? EndOfLine { get; init; }

    public FileEncoding? Encoding { get; init; }

    public bool? InsertFinalNewline { get; init; }

    public IndentStyle IndentStyle { get; init; } = IndentStyle.Space;

    public int IndentSize { get; init; } = 4;

    public int TabWidth { get; init; } = 4;
}

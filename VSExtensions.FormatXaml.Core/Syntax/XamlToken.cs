namespace VSExtensions.FormatXaml.Core.Syntax;

public sealed record XamlToken(XamlTokenKind Kind, TextRange Range)
{
    public TextRange Name { get; init; }

    public IReadOnlyList<XamlAttributeToken> Attributes { get; init; } = [];

    public bool IsEmptyElement { get; init; }

    public bool IsProtected { get; init; }
}

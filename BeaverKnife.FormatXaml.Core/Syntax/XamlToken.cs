namespace BeaverKnife.FormatXaml.Core.Syntax;

using System.Collections.Immutable;

public readonly record struct XamlToken(XamlTokenKind Kind, TextRange Range)
{
    public TextRange Name { get; init; }

    public ImmutableArray<XamlAttributeToken> Attributes { get; init; } = [];

    public bool IsEmptyElement { get; init; }

    public bool IsProtected { get; init; }
}

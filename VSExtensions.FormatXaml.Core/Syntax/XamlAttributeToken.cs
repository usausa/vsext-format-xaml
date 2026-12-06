namespace VSExtensions.FormatXaml.Core.Syntax;

public sealed record XamlAttributeToken(TextRange Name, TextRange Value)
{
    public TextRange Range => new(Name.Offset, Value.End - Name.Offset);
}

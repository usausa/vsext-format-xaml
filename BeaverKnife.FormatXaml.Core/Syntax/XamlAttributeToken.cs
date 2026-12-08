namespace BeaverKnife.FormatXaml.Core.Syntax;

public readonly record struct XamlAttributeToken(TextRange Name, TextRange Value)
{
    public TextRange Range => new(Name.Offset, Value.End - Name.Offset);
}

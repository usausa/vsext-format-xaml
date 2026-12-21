namespace BeaverKnife.FormatXaml.Core.Formatting;

internal readonly record struct MarkupExtensionToken(MarkupExtensionTokenKind Kind, int Offset, int Length)
{
    public int End => Offset + Length;
}

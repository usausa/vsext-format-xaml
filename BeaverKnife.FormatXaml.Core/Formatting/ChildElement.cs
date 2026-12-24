namespace BeaverKnife.FormatXaml.Core.Formatting;

internal readonly record struct ChildElement(int First, int Index, int Last, bool IsProperty, ChildSeparation Separation)
{
    public bool HasComment => First != Index;
}

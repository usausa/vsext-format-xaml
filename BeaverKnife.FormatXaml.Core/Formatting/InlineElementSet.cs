namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class InlineElementSet
{
    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> names;

    public InlineElementSet(IEnumerable<string> names)
    {
        this.names = new HashSet<string>(names, StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
    }

    public bool Contains(string source, TextRange range)
    {
        var name = source.AsSpan(range.Offset, range.Length);
        var separator = name.IndexOf(':');
        return names.Contains(name) || ((separator >= 0) && names.Contains(name[(separator + 1)..]));
    }
}

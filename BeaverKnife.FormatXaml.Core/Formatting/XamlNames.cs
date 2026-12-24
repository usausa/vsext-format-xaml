namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Syntax;

public static class XamlNames
{
    public const int MaxElementNames = 1024;

    public static bool IsValidElementName(string name) =>
        (name.Length > 0) && !name.Any(Char.IsWhiteSpace) && (name.Count(static x => x == ':') <= 1) && !name.StartsWith(':') && !name.EndsWith(':');

    internal static ReadOnlySpan<char> GetLocalName(string source, TextRange range)
    {
        var name = source.AsSpan(range.Offset, range.Length);
        return name[(name.IndexOf(':') + 1)..];
    }
}

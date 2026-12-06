namespace BeaverKnife.FormatXaml.Core.Formatting;

public static class XamlNames
{
    public const int MaxElementNames = 1024;

    public static bool IsValidElementName(string name) =>
        (name.Length > 0) && !name.Any(Char.IsWhiteSpace) && (name.Count(static x => x == ':') <= 1) && !name.StartsWith(':') && !name.EndsWith(':');
}

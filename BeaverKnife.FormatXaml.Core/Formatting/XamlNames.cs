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

    internal static bool IsString(ReadOnlySpan<char> localName) => localName is "String";

    internal static bool RequiresEndTag(string source, in XamlToken token)
    {
        foreach (ref readonly var attribute in token.Attributes.AsSpan())
        {
            if (source.AsSpan(attribute.Name.Offset, attribute.Name.Length).SequenceEqual(XamlScanner.XmlSpace))
            {
                return true;
            }
        }

        return GetLocalName(source, token.Name) is
            "Arguments" or "BackgroundSizing" or "Boolean" or "Brush" or "CacheMode" or "Color" or "CornerRadius" or "Double" or "Duration" or "FontFamily" or "FontWeight" or
            "GeneratorPosition" or "Geometry" or "GridLength" or "HorizontalAlignment" or "IconElement" or "ImageSource" or "Int32" or "KeyGesture" or "KeyTime" or
            "ListViewItemPresenterCheckMode" or "Matrix" or "Matrix3D" or "Point" or "PropertyPath" or "Rect" or "RepeatBehavior" or "RoutedEvent" or "ScrollingIndicatorMode" or
            "Single" or "Size" or "String" or "Symbol" or "TextTrimming" or "Thickness" or "TimeSpan" or "Transform" or "Type" or "Uri" or "VerticalAlignment" or "Visibility" or
            "XmlLanguage";
    }
}

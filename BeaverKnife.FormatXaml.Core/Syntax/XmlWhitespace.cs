namespace BeaverKnife.FormatXaml.Core.Syntax;

using System.Buffers;

internal static class XmlWhitespace
{
    private static readonly SearchValues<char> Values = SearchValues.Create(" \t\r\n");

    public static bool IsWhitespace(char c) => c is ' ' or '\t' or '\r' or '\n';

    public static bool IsWhitespace(ReadOnlySpan<char> text) => !text.ContainsAnyExcept(Values);
}

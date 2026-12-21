namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Buffers;

using BeaverKnife.FormatXaml.Core.Syntax;

internal static class MarkupExtensionParser
{
    public const int MaxDepth = 32;

    private const string Escape = "{}";

    private static readonly SearchValues<char> LineControls = SearchValues.Create("\t\r\n");

    private static readonly HashSet<string> KnownNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "AppThemeBinding",
        "Array",
        "Binding",
        "CompiledBinding",
        "ComponentResourceKey",
        "CustomResource",
        "DataTemplate",
        "DynamicResource",
        "FontImage",
        "Null",
        "OnFormFactor",
        "OnIdiom",
        "OnPlatform",
        "Reference",
        "ReflectionBinding",
        "RelativeSource",
        "ResolveByName",
        "Static",
        "StaticResource",
        "TemplateBinding",
        "ThemeDictionary",
        "ThemeResource",
        "Type"
    };

    private static readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> KnownNameLookup = KnownNames.GetAlternateLookup<ReadOnlySpan<char>>();

    public static bool IsCandidate(ReadOnlySpan<char> value) =>
        (value.Length > 2) && (value[0] == '{') && (value[1] != '}');

    public static bool TryParse(ReadOnlySpan<char> value, List<MarkupExtensionToken> tokens)
    {
        tokens.Clear();
        if (!IsCandidate(value) || value.ContainsAny('\\', '&'))
        {
            return false;
        }

        var position = 0;
        if (ParseExtension(value, ref position, 0, tokens) && (position == value.Length))
        {
            return true;
        }

        tokens.Clear();
        return false;
    }

    public static bool AreEqual(ReadOnlySpan<char> x, List<MarkupExtensionToken> xTokens, ReadOnlySpan<char> y, List<MarkupExtensionToken> yTokens)
    {
        if (xTokens.Count != yTokens.Count)
        {
            return false;
        }

        for (var i = 0; i < xTokens.Count; i++)
        {
            var left = xTokens[i];
            var right = yTokens[i];
            if ((left.Kind != right.Kind) || !x.Slice(left.Offset, left.Length).SequenceEqual(y.Slice(right.Offset, right.Length)))
            {
                return false;
            }
        }

        return true;
    }

    private static bool ParseExtension(ReadOnlySpan<char> value, ref int position, int depth, List<MarkupExtensionToken> tokens)
    {
        if (depth >= MaxDepth)
        {
            return false;
        }

        var nameStart = SkipSpaces(value, position + 1);
        var nameEnd = SkipName(value, nameStart);
        if ((nameEnd == nameStart) || !IsKnownName(value[nameStart..nameEnd]))
        {
            return false;
        }

        tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.Start, nameStart, nameEnd - nameStart));
        if ((nameEnd == value.Length) || (value[nameEnd] is not (' ' or '}')))
        {
            return false;
        }

        position = SkipSpaces(value, nameEnd);
        if (position == value.Length)
        {
            return false;
        }

        if (value[position] == '}')
        {
            tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.End, position, 1));
            position++;
            return true;
        }

        while (ParseArgument(value, ref position, depth, tokens))
        {
            position = SkipSpaces(value, position);
            if (position == value.Length)
            {
                return false;
            }

            if (value[position] == '}')
            {
                tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.End, position, 1));
                position++;
                return true;
            }

            if (value[position] != ',')
            {
                return false;
            }

            position = SkipWhitespace(value, position + 1);
            if ((position == value.Length) || (value[position] is ',' or '}'))
            {
                return false;
            }
        }

        return false;
    }

    private static bool ParseArgument(ReadOnlySpan<char> value, ref int position, int depth, List<MarkupExtensionToken> tokens)
    {
        if (IsExtensionStart(value, position) || IsQuote(value[position]))
        {
            return ParseValue(value, ref position, depth, tokens);
        }

        var start = position;
        if (!ScanUnquoted(value, ref position, out var end))
        {
            return false;
        }

        if (value[position] != '=')
        {
            tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.Value, start, end - start));
            return true;
        }

        if (!IsMemberName(value[start..end]))
        {
            return false;
        }

        tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.Member, start, end - start));
        position = SkipSpaces(value, position + 1);
        return (position < value.Length) && ParseValue(value, ref position, depth, tokens);
    }

    private static bool ParseValue(ReadOnlySpan<char> value, ref int position, int depth, List<MarkupExtensionToken> tokens)
    {
        if (IsExtensionStart(value, position))
        {
            return ParseExtension(value, ref position, depth + 1, tokens);
        }

        if (IsQuote(value[position]))
        {
            var close = value[(position + 1)..].IndexOf(value[position]);
            if ((close < 0) || value.Slice(position + 1, close).ContainsAny(LineControls))
            {
                return false;
            }

            tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.Value, position, close + 2));
            position += close + 2;
            return true;
        }

        var start = position;
        if (!ScanUnquoted(value, ref position, out var end) || (value[position] == '='))
        {
            return false;
        }

        tokens.Add(new MarkupExtensionToken(MarkupExtensionTokenKind.Value, start, end - start));
        return true;
    }

    private static bool ScanUnquoted(ReadOnlySpan<char> value, ref int position, out int end)
    {
        var start = position;
        end = start;
        var literal = value[start..].StartsWith(Escape, StringComparison.Ordinal);
        var braces = 0;
        var brackets = 0;
        for (var i = literal ? start + Escape.Length : start; i < value.Length; i++)
        {
            var c = value[i];
            if (IsQuote(c) || LineControls.Contains(c))
            {
                return false;
            }

            if ((braces > 0) || (brackets > 0))
            {
                if (c is ',' or '=' or ' ')
                {
                    return false;
                }

                braces += GetDelta(c, '{', '}');
                brackets += GetDelta(c, '(', ')') + GetDelta(c, '[', ']');
                if ((braces < 0) || (brackets < 0))
                {
                    return false;
                }

                continue;
            }

            if (c is ',' or '}' or '=')
            {
                end = i;
                while ((end > start) && (value[end - 1] == ' '))
                {
                    end--;
                }

                position = i;
                return end > start;
            }

            if (c == '{')
            {
                if (!literal)
                {
                    return false;
                }

                braces++;
            }
            else if (c is '(' or '[')
            {
                brackets++;
            }
        }

        return false;
    }

    private static int GetDelta(char c, char open, char close) => c == open ? 1 : c == close ? -1 : 0;

    private static bool IsKnownName(ReadOnlySpan<char> name) =>
        name.Contains(':') || KnownNameLookup.Contains(name);

    private static bool IsMemberName(ReadOnlySpan<char> name)
    {
        if (!IsNameStart(name[0]))
        {
            return false;
        }

        foreach (var c in name[1..])
        {
            if (!IsNameChar(c) && (c is not ('.' or ':')))
            {
                return false;
            }
        }

        return true;
    }

    private static int SkipName(ReadOnlySpan<char> value, int position)
    {
        var end = SkipNameChars(value, position, true);
        if ((end < value.Length) && (value[end] == ':') && (end > position))
        {
            var local = SkipNameChars(value, end + 1, false);
            return local > end + 1 ? local : position;
        }

        return value[position..end].ContainsAny('-', '.') ? position : end;
    }

    private static int SkipNameChars(ReadOnlySpan<char> value, int position, bool prefix)
    {
        if ((position == value.Length) || !IsNameStart(value[position]))
        {
            return position;
        }

        var i = position + 1;
        while ((i < value.Length) && (IsNameChar(value[i]) || (prefix && (value[i] is '-' or '.'))))
        {
            i++;
        }

        return i;
    }

    private static bool IsExtensionStart(ReadOnlySpan<char> value, int position) =>
        (value[position] == '{') && !value[position..].StartsWith(Escape, StringComparison.Ordinal);

    private static bool IsQuote(char c) => c is '\'' or '"';

    private static bool IsNameStart(char c) => Char.IsLetter(c) || (c == '_');

    private static bool IsNameChar(char c) => Char.IsLetterOrDigit(c) || (c == '_');

    private static int SkipSpaces(ReadOnlySpan<char> value, int position)
    {
        while ((position < value.Length) && (value[position] == ' '))
        {
            position++;
        }

        return position;
    }

    private static int SkipWhitespace(ReadOnlySpan<char> value, int position)
    {
        while ((position < value.Length) && XmlWhitespace.IsWhitespace(value[position]))
        {
            position++;
        }

        return position;
    }
}

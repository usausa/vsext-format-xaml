namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal static class TagLayout
{
    private const int CancellationInterval = 1024;

    private const string Space = " ";

    public static List<TextEdit> CreateEdits(string source, IReadOnlyList<XamlToken> tokens, FormatterOptions options, CancellationToken cancellationToken)
    {
        var edits = new List<TextEdit>();
        var context = new LayoutContext(
            options,
            LineBreak.Detect(source),
            options.IndentStyle == IndentStyle.Tab ? "\t" : new string(' ', options.IndentSize),
            options.NoWrapElements.Count > 0 ? new HashSet<string>(options.NoWrapElements, StringComparer.Ordinal) : null,
            options.SeparateAttributeGroups ? AttributeGroupMatcher.Create(options.AttributeGroups) : null);
        for (var i = 0; i < tokens.Count; i++)
        {
            if ((i % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var token = tokens[i];
            if ((token.Kind != XamlTokenKind.StartTag) || token.IsProtected)
            {
                continue;
            }

            AddEdits(source, token, context, edits);
        }

        return edits;
    }

    private static void AddEdits(string source, XamlToken token, LayoutContext context, List<TextEdit> edits)
    {
        var options = context.Options;
        var attributes = token.Attributes;
        var wrap = (options.WrapMode == WrapMode.Attributes) &&
                   (attributes.Count > options.MaxAttributesOnOneLine) &&
                   !IsNoWrapElement(source, token, context);

        var previousEnd = token.Name.End;
        var wrapped = false;
        var linePrefix = string.Empty;
        if (wrap)
        {
            linePrefix = GetOutputLinePrefix(source, token.Range.Offset, edits);
            var continuation = GetContinuation(source, token, context, linePrefix);
            var continuationColumn = Measure(0, continuation.AsSpan(context.LineBreak.Length), options.TabWidth, false);
            var column = Measure(0, string.Concat(linePrefix, source.AsSpan(token.Range.Offset, token.Name.End - token.Range.Offset)), options.TabWidth, false);
            var onLine = 0;
            var previousGroup = -1;
            for (var i = 0; i < attributes.Count; i++)
            {
                var text = source.AsSpan(attributes[i].Range.Offset, attributes[i].Range.Length);
                var group = context.Groups?.GetGroup(source.AsSpan(attributes[i].Name.Offset, attributes[i].Name.Length)) ?? 0;
                if (IsBreakBefore(i, onLine, group, previousGroup, column, text, options))
                {
                    AddEdit(source, previousEnd, attributes[i].Range.Offset, continuation, edits);
                    wrapped = true;
                    column = Measure(continuationColumn, text, options.TabWidth, false);
                    onLine = 1;
                }
                else
                {
                    AddEdit(source, previousEnd, attributes[i].Range.Offset, Space, edits);
                    column = Measure(column + 1, text, options.TabWidth, false);
                    onLine++;
                }

                previousGroup = group;
                previousEnd = attributes[i].Range.End;
            }
        }
        else
        {
            foreach (var attribute in attributes)
            {
                AddEdit(source, previousEnd, attribute.Range.Offset, Space, edits);
                previousEnd = attribute.Range.End;
            }
        }

        var closeOffset = token.Range.End - (token.IsEmptyElement ? 2 : 1);
        string closing;
        if (wrapped && options.ClosingBracketOnNewLine)
        {
            closing = string.Concat(context.LineBreak, linePrefix.AsSpan(0, linePrefix.Length - linePrefix.AsSpan().TrimStart(" \t").Length));
        }
        else
        {
            closing = token.IsEmptyElement && options.SpaceBeforeClosingSlash ? Space : string.Empty;
        }

        AddEdit(source, previousEnd, closeOffset, closing, edits);
    }

    private static bool IsNoWrapElement(string source, XamlToken token, LayoutContext context) =>
        (context.NoWrapElements is { } names) &&
        names.GetAlternateLookup<ReadOnlySpan<char>>().Contains(source.AsSpan(token.Name.Offset, token.Name.Length));

    private static bool IsBreakBefore(int index, int onLine, int group, int previousGroup, int column, ReadOnlySpan<char> text, FormatterOptions options)
    {
        if (index == 0)
        {
            return !options.FirstAttributeOnSameLine;
        }

        if ((index == 1) && options.FirstAttributeOnSameLine)
        {
            return true;
        }

        return ((options.MaxAttributesPerLine is { } perLine) && (onLine >= perLine)) ||
               (options.SeparateAttributeGroups && (group != previousGroup)) ||
               ((options.MaxLineLength is { } maxLength) && (Measure(column + 1, text, options.TabWidth, true) > maxLength));
    }

    private static int Measure(int column, ReadOnlySpan<char> text, int tabWidth, bool firstLineOnly)
    {
        foreach (var c in text)
        {
            if (c is '\r' or '\n')
            {
                if (firstLineOnly)
                {
                    break;
                }

                column = 0;
            }
            else if (c == '\t')
            {
                column += tabWidth - (column % tabWidth);
            }
            else
            {
                column++;
            }
        }

        return column;
    }

    private static string GetContinuation(string source, XamlToken token, LayoutContext context, string linePrefix)
    {
        if ((context.Options.AttributeIndent == AttributeIndent.Align) && context.Options.FirstAttributeOnSameLine)
        {
            var prefix = string.Concat(linePrefix, source.AsSpan(token.Range.Offset, token.Name.End - token.Range.Offset), Space);
            return string.Concat(context.LineBreak, ToAlignment(prefix));
        }

        return string.Concat(context.LineBreak, GetLineIndent(source, token.Range.Offset), context.IndentUnit);
    }

    private static string GetOutputLinePrefix(string source, int offset, List<TextEdit> edits)
    {
        var parts = new List<string>();
        var position = offset;
        for (var i = edits.Count - 1; ; i--)
        {
            var segmentStart = i >= 0 ? edits[i].Offset + edits[i].Length : 0;
            var lineBreak = source.AsSpan(segmentStart, position - segmentStart).LastIndexOfAny('\r', '\n');
            if (lineBreak >= 0)
            {
                parts.Add(source[(segmentStart + lineBreak + 1)..position]);
                break;
            }

            parts.Add(source[segmentStart..position]);
            if (i < 0)
            {
                break;
            }

            var replacement = edits[i].Replacement;
            var replacementBreak = replacement.AsSpan().LastIndexOfAny('\r', '\n');
            if (replacementBreak >= 0)
            {
                parts.Add(replacement[(replacementBreak + 1)..]);
                break;
            }

            parts.Add(replacement);
            position = edits[i].Offset;
        }

        parts.Reverse();
        return string.Concat(parts);
    }

    private static string ToAlignment(string prefix) =>
        string.Create(prefix.Length, prefix, static (span, text) =>
        {
            for (var i = 0; i < text.Length; i++)
            {
                span[i] = text[i] == '\t' ? '\t' : ' ';
            }
        });

    private static void AddEdit(string source, int start, int end, string replacement, List<TextEdit> edits)
    {
        if (source.AsSpan(start, end - start).SequenceEqual(replacement))
        {
            return;
        }

        edits.Add(new TextEdit(start, end - start, replacement));
    }

    private static ReadOnlySpan<char> GetLineIndent(string source, int offset)
    {
        var lineStart = offset;
        while ((lineStart > 0) && (source[lineStart - 1] is not ('\n' or '\r')))
        {
            lineStart--;
        }

        var indentEnd = lineStart;
        while ((indentEnd < offset) && (source[indentEnd] is ' ' or '\t'))
        {
            indentEnd++;
        }

        return source.AsSpan(lineStart, indentEnd - lineStart);
    }

    private sealed record LayoutContext(
        FormatterOptions Options,
        string LineBreak,
        string IndentUnit,
        HashSet<string>? NoWrapElements,
        AttributeGroupMatcher? Groups);
}

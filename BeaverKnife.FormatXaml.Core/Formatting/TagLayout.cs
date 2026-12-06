namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text;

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
            options.SeparateAttributeGroups || options.SortAttributes ? AttributeGroupMatcher.Create(options.AttributeGroups) : null);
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
        var order = options.SortAttributes ? GetSortedOrder(source, attributes, context) : null;
        var wrap = (options.WrapMode == WrapMode.Attributes) &&
                   (attributes.Count > options.MaxAttributesOnOneLine) &&
                   !IsNoWrapElement(source, token, context);

        var separators = new string[attributes.Count];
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
                var attribute = attributes[order?[i] ?? i];
                var text = source.AsSpan(attribute.Range.Offset, attribute.Range.Length);
                var group = context.Groups?.GetGroup(source.AsSpan(attribute.Name.Offset, attribute.Name.Length)) ?? 0;
                if (IsBreakBefore(i, onLine, group, previousGroup, column, text, options))
                {
                    separators[i] = continuation;
                    wrapped = true;
                    column = Measure(continuationColumn, text, options.TabWidth, false);
                    onLine = 1;
                }
                else
                {
                    separators[i] = Space;
                    column = Measure(column + 1, text, options.TabWidth, false);
                    onLine++;
                }

                previousGroup = group;
            }
        }
        else
        {
            Array.Fill(separators, Space);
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

        if (order is not null)
        {
            var builder = new StringBuilder();
            for (var i = 0; i < attributes.Count; i++)
            {
                builder.Append(separators[i]).Append(source.AsSpan(attributes[order[i]].Range.Offset, attributes[order[i]].Range.Length));
            }

            builder.Append(closing);
            AddEdit(source, token.Name.End, closeOffset, builder.ToString(), edits);
            return;
        }

        var previousEnd = token.Name.End;
        for (var i = 0; i < attributes.Count; i++)
        {
            AddEdit(source, previousEnd, attributes[i].Range.Offset, separators[i], edits);
            previousEnd = attributes[i].Range.End;
        }

        AddEdit(source, previousEnd, closeOffset, closing, edits);
    }

    private static int[]? GetSortedOrder(string source, IReadOnlyList<XamlAttributeToken> attributes, LayoutContext context)
    {
        if ((attributes.Count < 2) || (context.Groups is not { } groups))
        {
            return null;
        }

        var ranks = new AttributeRank[attributes.Count];
        var order = new int[attributes.Count];
        for (var i = 0; i < attributes.Count; i++)
        {
            ranks[i] = groups.GetRank(source.AsSpan(attributes[i].Name.Offset, attributes[i].Name.Length));
            order[i] = i;
        }

        var byName = context.Options.SortAttributesByName;
        Array.Sort(order, (x, y) =>
        {
            var result = ranks[x].Group.CompareTo(ranks[y].Group);
            if (result == 0)
            {
                result = ranks[x].Priority.CompareTo(ranks[y].Priority);
            }

            if ((result == 0) && byName)
            {
                result = source.AsSpan(attributes[x].Name.Offset, attributes[x].Name.Length).SequenceCompareTo(source.AsSpan(attributes[y].Name.Offset, attributes[y].Name.Length));
            }

            return result != 0 ? result : x.CompareTo(y);
        });

        for (var i = 0; i < order.Length; i++)
        {
            if (order[i] != i)
            {
                return order;
            }
        }

        return null;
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

        if ((index == 1) && options.FirstAttributeOnSameLine && !options.FillFirstLine)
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

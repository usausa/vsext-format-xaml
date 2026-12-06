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
        var lineBreak = LineBreak.Detect(source);
        var indentUnit = options.IndentStyle == IndentStyle.Tab ? "\t" : new string(' ', options.IndentSize);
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

            AddEdits(source, token, options, lineBreak, indentUnit, edits);
        }

        return edits;
    }

    private static void AddEdits(string source, XamlToken token, FormatterOptions options, string lineBreak, string indentUnit, List<TextEdit> edits)
    {
        var attributes = token.Attributes;
        var wrap = (options.WrapMode == WrapMode.Attributes) && (attributes.Count > options.MaxAttributesOnOneLine);
        var continuation = wrap ? GetContinuation(source, token, options, lineBreak, indentUnit, edits) : string.Empty;

        var previousEnd = token.Name.End;
        for (var i = 0; i < attributes.Count; i++)
        {
            var separator = wrap ? GetWrappedSeparator(i, options, continuation) : Space;
            AddEdit(source, previousEnd, attributes[i].Range.Offset, separator, edits);
            previousEnd = attributes[i].Range.End;
        }

        var closeOffset = token.Range.End - (token.IsEmptyElement ? 2 : 1);
        AddEdit(source, previousEnd, closeOffset, token.IsEmptyElement ? Space : string.Empty, edits);
    }

    private static string GetContinuation(string source, XamlToken token, FormatterOptions options, string lineBreak, string indentUnit, List<TextEdit> edits)
    {
        if ((options.AttributeIndent == AttributeIndent.Align) && options.FirstAttributeOnSameLine)
        {
            var prefix = string.Concat(GetOutputLinePrefix(source, token.Range.Offset, edits), source.AsSpan(token.Range.Offset, token.Name.End - token.Range.Offset), Space);
            return string.Concat(lineBreak, ToAlignment(prefix));
        }

        return string.Concat(lineBreak, GetLineIndent(source, token.Range.Offset), indentUnit);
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

    private static string GetWrappedSeparator(int index, FormatterOptions options, string continuation)
    {
        var position = index;
        if (options.FirstAttributeOnSameLine)
        {
            if (index == 0)
            {
                return Space;
            }

            position--;
        }

        if (options.MaxAttributesPerLine is not { } perLine)
        {
            return position == 0 ? continuation : Space;
        }

        return (position % perLine) == 0 ? continuation : Space;
    }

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
}

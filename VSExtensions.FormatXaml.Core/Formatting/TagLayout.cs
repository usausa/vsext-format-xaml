namespace VSExtensions.FormatXaml.Core.Formatting;

using VSExtensions.FormatXaml.Core.Options;
using VSExtensions.FormatXaml.Core.Syntax;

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
        var continuation = string.Concat(lineBreak, GetLineIndent(source, token.Range.Offset), indentUnit);
        var wrap = (options.WrapMode == WrapMode.Attributes) && (attributes.Count > options.MaxAttributesOnOneLine);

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

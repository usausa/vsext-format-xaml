namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Syntax;

internal static class CommentLayout
{
    private const string CommentStart = "<!--";

    private const string CommentEnd = "-->";

    private const string Region = "#region";

    private const string EndRegion = "#endregion";

    public static void AddEdits(string source, in XamlToken token, string padding, List<TextEdit> edits)
    {
        var start = token.Range.Offset + CommentStart.Length;
        var content = source.AsSpan(start, token.Range.End - CommentEnd.Length - start);
        if (content.ContainsAny('\r', '\n'))
        {
            return;
        }

        var first = content.IndexOfAnyExcept(' ', '\t');
        if (first < 0)
        {
            return;
        }

        var last = content.LastIndexOfAnyExcept(' ', '\t');
        var text = content[first..(last + 1)];
        if ((text.Contains('<') && text.Contains('>')) ||
            text.Contains(Region, StringComparison.Ordinal) ||
            text.Contains(EndRegion, StringComparison.Ordinal) ||
            ((padding.Length == 0) && (text[^1] == '-')))
        {
            return;
        }

        AddEdit(source, start, start + first, padding, edits);
        AddEdit(source, start + last + 1, start + content.Length, padding, edits);
    }

    private static void AddEdit(string source, int start, int end, string replacement, List<TextEdit> edits)
    {
        if (!source.AsSpan(start, end - start).SequenceEqual(replacement))
        {
            edits.Add(new TextEdit(start, end - start, replacement));
        }
    }
}

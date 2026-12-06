namespace VSExtensions.FormatXaml.Core.Formatting;

using System.Text;

public static class TextEdits
{
    public static bool IsValid(string source, IReadOnlyList<TextEdit> edits)
    {
        var previousOffset = -1;
        var previousEnd = 0;
        foreach (var edit in edits)
        {
            if ((edit.Offset <= previousOffset) ||
                (edit.Offset < previousEnd) ||
                (edit.Length < 0) ||
                (edit.Offset + edit.Length > source.Length))
            {
                return false;
            }

            previousOffset = edit.Offset;
            previousEnd = edit.Offset + edit.Length;
        }

        return true;
    }

    public static string Apply(string source, IReadOnlyList<TextEdit> edits)
    {
        if (!IsValid(source, edits))
        {
            throw new ArgumentException(null, nameof(edits));
        }

        var builder = new StringBuilder(source.Length);
        var position = 0;
        foreach (var edit in edits)
        {
            builder.Append(source, position, edit.Offset - position);
            builder.Append(edit.Replacement);
            position = edit.Offset + edit.Length;
        }

        builder.Append(source, position, source.Length - position);
        return builder.ToString();
    }
}

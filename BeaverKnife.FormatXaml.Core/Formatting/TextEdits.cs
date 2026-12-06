namespace BeaverKnife.FormatXaml.Core.Formatting;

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

    public static IReadOnlyList<TextEdit> Merge(string source, IReadOnlyList<TextEdit> edits, int maxCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        if (edits.Count <= maxCount)
        {
            return edits;
        }

        if (!IsValid(source, edits))
        {
            throw new ArgumentException(null, nameof(edits));
        }

        var groupSize = (edits.Count + maxCount - 1) / maxCount;
        var merged = new List<TextEdit>(maxCount);
        var builder = new StringBuilder();
        for (var first = 0; first < edits.Count; first += groupSize)
        {
            var last = Math.Min(first + groupSize, edits.Count) - 1;
            builder.Clear();
            for (var i = first; i <= last; i++)
            {
                if (i > first)
                {
                    var previousEnd = edits[i - 1].Offset + edits[i - 1].Length;
                    builder.Append(source, previousEnd, edits[i].Offset - previousEnd);
                }

                builder.Append(edits[i].Replacement);
            }

            var offset = edits[first].Offset;
            merged.Add(new TextEdit(offset, edits[last].Offset + edits[last].Length - offset, builder.ToString()));
        }

        return merged;
    }
}

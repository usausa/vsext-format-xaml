namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Runtime.InteropServices;
using System.Text;

public static class TextEdits
{
    public static bool IsValid(string source, IReadOnlyList<TextEdit> edits) => IsValid(source, AsSpan(edits));

    public static string Apply(string source, IReadOnlyList<TextEdit> edits) => Apply(source, AsSpan(edits));

    public static IReadOnlyList<TextEdit> Merge(string source, IReadOnlyList<TextEdit> edits, int maxCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxCount, 1);
        if (edits.Count <= maxCount)
        {
            return edits;
        }

        var span = AsSpan(edits);
        if (!IsValid(source, span))
        {
            throw new ArgumentException(null, nameof(edits));
        }

        var groupSize = (span.Length + maxCount - 1) / maxCount;
        var merged = new List<TextEdit>(maxCount);
        var builder = new StringBuilder();
        for (var first = 0; first < span.Length; first += groupSize)
        {
            var last = Math.Min(first + groupSize, span.Length) - 1;
            builder.Clear();
            for (var i = first; i <= last; i++)
            {
                if (i > first)
                {
                    var previousEnd = span[i - 1].Offset + span[i - 1].Length;
                    builder.Append(source, previousEnd, span[i].Offset - previousEnd);
                }

                builder.Append(span[i].Replacement);
            }

            var offset = span[first].Offset;
            merged.Add(new TextEdit(offset, span[last].Offset + span[last].Length - offset, builder.ToString()));
        }

        return merged;
    }

    internal static bool IsValid(string source, ReadOnlySpan<TextEdit> edits)
    {
        var previousOffset = -1;
        var previousEnd = 0;
        foreach (ref readonly var edit in edits)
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

    internal static string Apply(string source, ReadOnlySpan<TextEdit> edits)
    {
        if (!IsValid(source, edits))
        {
            throw new ArgumentException(null, nameof(edits));
        }

        if (edits.IsEmpty)
        {
            return source;
        }

        var length = source.Length;
        foreach (ref readonly var edit in edits)
        {
            length += edit.Replacement.Length - edit.Length;
        }

        return string.Create(length, new ApplyState(source, edits), static (span, state) =>
        {
            var position = 0;
            foreach (ref readonly var edit in state.Edits)
            {
                state.Source.AsSpan(position, edit.Offset - position).CopyTo(span);
                span = span[(edit.Offset - position)..];
                edit.Replacement.CopyTo(span);
                span = span[edit.Replacement.Length..];
                position = edit.Offset + edit.Length;
            }

            state.Source.AsSpan(position).CopyTo(span);
        });
    }

    private static ReadOnlySpan<TextEdit> AsSpan(IReadOnlyList<TextEdit> edits) => edits switch
    {
        List<TextEdit> list => CollectionsMarshal.AsSpan(list),
        TextEdit[] array => array,
        _ => edits.ToArray()
    };

    private readonly ref struct ApplyState
    {
        public ApplyState(string source, ReadOnlySpan<TextEdit> edits)
        {
            Source = source;
            Edits = edits;
        }

        public string Source { get; }

        public ReadOnlySpan<TextEdit> Edits { get; }
    }
}

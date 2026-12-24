namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text;

using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class SortedSource
{
    private readonly int[] order;

    public SortedSource(string source, ReadOnlySpan<XamlToken> tokens, int[] order)
    {
        this.order = order;
        var builder = new StringBuilder(source.Length);
        foreach (var index in order)
        {
            builder.Append(source, tokens[index].Range.Offset, tokens[index].Range.Length);
        }

        Text = builder.ToString();
    }

    public string Text { get; }

    public bool IsValid(ReadOnlySpan<XamlToken> tokens, ReadOnlySpan<XamlToken> sortedTokens)
    {
        if ((sortedTokens.Length != tokens.Length) || (order.Distinct().Count() != tokens.Length))
        {
            return false;
        }

        for (var i = 0; i < tokens.Length; i++)
        {
            ref readonly var before = ref tokens[order[i]];
            ref readonly var after = ref sortedTokens[i];
            if ((before.Kind != after.Kind) ||
                (before.Range.Length != after.Range.Length) ||
                (before.IsPreserved != after.IsPreserved) ||
                (before.IsExcluded != after.IsExcluded))
            {
                return false;
            }
        }

        return true;
    }

    public List<TextEdit> CreateEdits(string source, ReadOnlySpan<XamlToken> tokens)
    {
        var edits = new List<TextEdit>();
        var builder = new StringBuilder();
        var kept = FindKept(tokens);
        var offset = 0;
        for (var i = 0; i < order.Length; i++)
        {
            var range = tokens[order[i]].Range;
            if (kept[i])
            {
                AddEdit(source, offset, range.Offset, builder, edits);
                offset = range.End;
            }
            else
            {
                builder.Append(source, range.Offset, range.Length);
            }
        }

        AddEdit(source, offset, source.Length, builder, edits);
        return edits;
    }

    private static void AddEdit(string source, int start, int end, StringBuilder builder, List<TextEdit> edits)
    {
        var replacement = builder.ToString();
        builder.Clear();
        if (!source.AsSpan(start, end - start).SequenceEqual(replacement))
        {
            edits.Add(new TextEdit(start, end - start, replacement));
        }
    }

    private bool[] FindKept(ReadOnlySpan<XamlToken> tokens)
    {
        var lengths = new int[order.Length];
        var previous = new int[order.Length];
        var longest = new int[order.Length + 1];
        longest.AsSpan().Fill(-1);
        var last = 0;
        for (var i = 0; i < order.Length; i++)
        {
            previous[i] = -1;
            for (var j = order[i]; j > 0; j -= j & -j)
            {
                previous[i] = SelectLonger(lengths, previous[i], longest[j]);
            }

            lengths[i] = tokens[order[i]].Range.Length + (previous[i] < 0 ? 0 : lengths[previous[i]]);
            for (var j = order[i] + 1; j <= order.Length; j += j & -j)
            {
                longest[j] = SelectLonger(lengths, longest[j], i);
            }

            last = SelectLonger(lengths, last, i);
        }

        var kept = new bool[order.Length];
        for (var i = last; i >= 0; i = previous[i])
        {
            kept[i] = true;
        }

        return kept;
    }

    private static int SelectLonger(int[] lengths, int x, int y) =>
        (y < 0) || ((x >= 0) && (lengths[x] >= lengths[y])) ? x : y;
}

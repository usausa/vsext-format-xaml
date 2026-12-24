namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Runtime.InteropServices;

internal sealed class ChildOrder
{
    public const int MaxCount = 4096;

    private readonly IChildComparer comparer;

    private readonly Comparison<int> compareUnits;

    private readonly Func<int, int, bool> keepsUnitOrder;

    private readonly Comparison<int> compareBlocks;

    private readonly Func<int, int, bool> keepsBlockOrder;

    private readonly List<int> units = [];

    private readonly List<int> starts = [];

    private readonly List<int> blocks = [];

    public ChildOrder(IChildComparer comparer)
    {
        this.comparer = comparer;
        compareUnits = comparer.Compare;
        keepsUnitOrder = comparer.KeepsOrder;
        compareBlocks = CompareBlocks;
        keepsBlockOrder = KeepsBlockOrder;
    }

    public void Sort(ReadOnlySpan<ChildElement> children, Span<int> sequence, Span<int> gaps, CancellationToken cancellationToken)
    {
        var start = 0;
        for (var i = 1; i <= sequence.Length; i++)
        {
            if ((i < sequence.Length) && (comparer.GetSection(i) == comparer.GetSection(start)) && (GetSeparation(children, gaps, i) != ChildSeparation.Comment))
            {
                continue;
            }

            if ((comparer.GetSection(start) >= 0) && (i - start is > 1 and <= MaxCount))
            {
                SortSection(children, sequence, gaps, start, i, cancellationToken);
            }

            start = i;
        }
    }

    private void SortSection(ReadOnlySpan<ChildElement> children, Span<int> sequence, Span<int> gaps, int start, int end, CancellationToken cancellationToken)
    {
        units.Clear();
        starts.Clear();
        blocks.Clear();
        for (var i = start; i < end; i++)
        {
            if ((i == start) || (GetSeparation(children, gaps, i) == ChildSeparation.BlankLine))
            {
                starts.Add(i - start);
                blocks.Add(blocks.Count);
            }

            units.Add(i);
        }

        starts.Add(units.Count);
        var changed = false;
        for (var i = 0; i < blocks.Count; i++)
        {
            changed |= SortBlock(children, sequence, starts[i], starts[i + 1], cancellationToken);
        }

        changed |= Arrange(CollectionsMarshal.AsSpan(blocks), compareBlocks, keepsBlockOrder, cancellationToken);
        if (!changed)
        {
            return;
        }

        var previousSequence = sequence[start..end].ToArray();
        var previousGaps = gaps[start..end].ToArray();
        var position = start;
        for (var i = 0; i < blocks.Count; i++)
        {
            var last = starts[blocks[i] + 1] - 1;
            for (var j = starts[blocks[i]]; j <= last; j++)
            {
                sequence[position] = previousSequence[units[j] - start];
                gaps[position] = previousGaps[j < last ? j : starts[i + 1] - 1];
                position++;
            }
        }
    }

    private bool SortBlock(ReadOnlySpan<ChildElement> children, ReadOnlySpan<int> sequence, int start, int end, CancellationToken cancellationToken)
    {
        if (!comparer.CommentsCoverFollowing)
        {
            return ArrangeUnits(HasHeading(children, sequence, start, end) ? start + 1 : start, end, cancellationToken);
        }

        var changed = false;
        var first = start;
        var index = start;
        while (index < end)
        {
            var next = index + 1;
            if (HasComment(children, sequence, index))
            {
                while ((next < end) && !HasComment(children, sequence, next))
                {
                    next++;
                }

                if (next - index > 1)
                {
                    changed |= ArrangeUnits(first, index, cancellationToken);
                    changed |= ArrangeUnits(index + 1, next, cancellationToken);
                    first = next;
                }
            }

            index = next;
        }

        return changed | ArrangeUnits(first, end, cancellationToken);
    }

    private bool HasHeading(ReadOnlySpan<ChildElement> children, ReadOnlySpan<int> sequence, int start, int end)
    {
        if (!HasComment(children, sequence, start))
        {
            return false;
        }

        for (var i = start + 1; i < end; i++)
        {
            if (!HasComment(children, sequence, i))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasComment(ReadOnlySpan<ChildElement> children, ReadOnlySpan<int> sequence, int index) => children[sequence[units[index]]].HasComment;

    private bool ArrangeUnits(int start, int end, CancellationToken cancellationToken) =>
        Arrange(CollectionsMarshal.AsSpan(units)[start..end], compareUnits, keepsUnitOrder, cancellationToken);

    private int CompareBlocks(int x, int y) => comparer.Compare(units[starts[x]], units[starts[y]]);

    private bool KeepsBlockOrder(int x, int y)
    {
        for (var i = starts[x]; i < starts[x + 1]; i++)
        {
            for (var j = starts[y]; j < starts[y + 1]; j++)
            {
                if (comparer.KeepsOrder(units[i], units[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static ChildSeparation GetSeparation(ReadOnlySpan<ChildElement> children, ReadOnlySpan<int> gaps, int index) =>
        children[gaps[index - 1] + 1].Separation;

    private static bool Arrange(Span<int> items, Comparison<int> compare, Func<int, int, bool> keepsOrder, CancellationToken cancellationToken)
    {
        if (IsSorted(items, compare))
        {
            return false;
        }

        var changed = false;
        var source = items.ToArray();
        var blockers = new int[source.Length];
        for (var i = 1; i < source.Length; i++)
        {
            for (var j = 0; j < i; j++)
            {
                if (keepsOrder(source[j], source[i]))
                {
                    blockers[i]++;
                }
            }
        }

        for (var i = 0; i < items.Length; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var next = -1;
            for (var j = 0; j < source.Length; j++)
            {
                if ((blockers[j] == 0) && ((next < 0) || (compare(source[j], source[next]) < 0)))
                {
                    next = j;
                }
            }

            blockers[next] = -1;
            for (var j = next + 1; j < source.Length; j++)
            {
                if ((blockers[j] > 0) && keepsOrder(source[next], source[j]))
                {
                    blockers[j]--;
                }
            }

            items[i] = source[next];
            changed |= next != i;
        }

        return changed;
    }

    private static bool IsSorted(ReadOnlySpan<int> items, Comparison<int> compare)
    {
        for (var i = 1; i < items.Length; i++)
        {
            if (compare(items[i - 1], items[i]) > 0)
            {
                return false;
            }
        }

        return true;
    }
}

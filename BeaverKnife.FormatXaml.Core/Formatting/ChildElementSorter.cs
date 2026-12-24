namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Runtime.InteropServices;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class ChildElementSorter
{
    private const int CancellationInterval = 1024;

    private const string CommentStart = "<!--";

    private const string FormatterMarker = "@formatter:";

    private const string ReSharperMarker = "ReSharper ";

    private const string Disable = "disable";

    private const string DisableOnce = "disable once";

    private const string Restore = "restore";

    private const string Region = "region";

    private const string End = "end";

    private const string VisualStateGroups = "VisualStateManager.VisualStateGroups";

    private const string Resources = ".Resources";

    private readonly string source;

    private readonly FormatterOptions options;

    private readonly int[] ends;

    private readonly int[] order;

    private readonly GridChildrenSorter? grids;

    private readonly SetterSorter? setters;

    private readonly bool placesVisualStates;

    private readonly List<ChildElement> children = [];

    private readonly List<int> sequence = [];

    private readonly List<int> gaps = [];

    private readonly List<int> moved = [];

    private bool changed;

    private ChildElementSorter(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options)
    {
        this.source = source;
        this.options = options;
        ends = FindEnds(tokens);
        order = Enumerable.Range(0, tokens.Length).ToArray();
        grids = SortsGridChildren(source, options) ? new GridChildrenSorter(source, ends) : null;
        setters = SortsSetters(source, options) ? new SetterSorter(source, ends, options) : null;
        placesVisualStates = PlacesVisualStates(source, options);
    }

    public static bool CanSort(string source, FormatterOptions options) =>
        SortsGridChildren(source, options) || SortsSetters(source, options) || PlacesVisualStates(source, options);

    public static SortedSource? Sort(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, CancellationToken cancellationToken)
    {
        var sorter = new ChildElementSorter(source, tokens, options);
        for (var i = tokens.Length - 1; i >= 0; i--)
        {
            if ((i % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            ref readonly var token = ref tokens[i];
            if ((token.Kind == XamlTokenKind.StartTag) && !token.IsEmptyElement && !token.IsProtected && sorter.ReadChildren(tokens, i))
            {
                sorter.Sort(tokens, i, cancellationToken);
            }
        }

        return sorter.changed ? new SortedSource(source, tokens, sorter.order) : null;
    }

    private static bool SortsGridChildren(string source, FormatterOptions options) =>
        options.SortGridChildren && source.Contains(GridChildrenSorter.AttributePrefix, StringComparison.Ordinal);

    private static bool SortsSetters(string source, FormatterOptions options) =>
        options.SortSetters && source.Contains(SetterSorter.ElementName, StringComparison.Ordinal);

    private static bool PlacesVisualStates(string source, FormatterOptions options) =>
        options.VisualStatesBeforeContent && source.Contains(VisualStateGroups, StringComparison.Ordinal);

    private static int[] FindEnds(ReadOnlySpan<XamlToken> tokens)
    {
        var ends = new int[tokens.Length];
        var elements = new Stack<int>();
        for (var i = 0; i < tokens.Length; i++)
        {
            ends[i] = i;
            if (tokens[i].Kind == XamlTokenKind.EndTag)
            {
                ends[elements.Pop()] = i;
            }
            else if ((tokens[i].Kind == XamlTokenKind.StartTag) && !tokens[i].IsEmptyElement)
            {
                elements.Push(i);
            }
        }

        return ends;
    }

    private bool ReadChildren(ReadOnlySpan<XamlToken> tokens, int index)
    {
        children.Clear();
        var end = ends[index];
        if (tokens[end].IsProtected)
        {
            return false;
        }

        var comment = -1;
        var sameLine = true;
        var separation = ChildSeparation.None;
        for (var i = index + 1; i < end; i++)
        {
            ref readonly var token = ref tokens[i];
            if (token.IsProtected)
            {
                return false;
            }

            var text = source.AsSpan(token.Range.Offset, token.Range.Length);
            switch (token.Kind)
            {
                case XamlTokenKind.Text when XmlWhitespace.IsWhitespace(text):
                    var lineBreaks = CountLineBreaks(text);
                    sameLine &= lineBreaks == 0;
                    if (lineBreaks > 1)
                    {
                        if (separation != ChildSeparation.Comment)
                        {
                            separation = comment >= 0 ? ChildSeparation.Comment : ChildSeparation.BlankLine;
                        }

                        comment = -1;
                    }

                    break;
                case XamlTokenKind.Comment when !IsMarker(text):
                    if (!sameLine)
                    {
                        comment = comment < 0 ? i : comment;
                    }
                    else if (children.Count > 0)
                    {
                        children[^1] = children[^1] with { Last = i };
                    }

                    break;
                case XamlTokenKind.StartTag:
                    children.Add(new ChildElement(comment < 0 ? i : comment, i, ends[i], XamlNames.GetLocalName(source, token.Name).Contains('.'), separation));
                    i = ends[i];
                    comment = -1;
                    sameLine = true;
                    separation = ChildSeparation.None;
                    break;
                default:
                    return false;
            }
        }

        return children.Count > 1;
    }

    private static int CountLineBreaks(ReadOnlySpan<char> text)
    {
        var count = 0;
        var previous = '\0';
        foreach (var c in text)
        {
            if ((c == '\r') || ((c == '\n') && (previous != '\r')))
            {
                count++;
            }

            previous = c;
        }

        return count;
    }

    private void Sort(ReadOnlySpan<XamlToken> tokens, int index, CancellationToken cancellationToken)
    {
        sequence.Clear();
        gaps.Clear();
        for (var i = 0; i < children.Count; i++)
        {
            sequence.Add(i);
            gaps.Add(i);
        }

        if (placesVisualStates)
        {
            PlaceVisualStates(tokens, index);
        }

        var elements = CollectionsMarshal.AsSpan(children);
        grids?.Sort(tokens, index, elements, CollectionsMarshal.AsSpan(sequence), CollectionsMarshal.AsSpan(gaps), cancellationToken);
        setters?.Sort(tokens, elements, CollectionsMarshal.AsSpan(sequence), CollectionsMarshal.AsSpan(gaps), cancellationToken);
        Move(tokens);
    }

    private void PlaceVisualStates(ReadOnlySpan<XamlToken> tokens, int index)
    {
        var groups = -1;
        var content = children.Count;
        for (var i = children.Count - 1; i >= 0; i--)
        {
            if (!children[i].IsProperty)
            {
                content = i;
            }
            else if (XamlNames.GetLocalName(source, tokens[children[i].Index].Name).SequenceEqual(VisualStateGroups))
            {
                if (groups >= 0)
                {
                    return;
                }

                groups = i;
            }
        }

        if ((groups < 0) ||
            (children[groups].Separation == ChildSeparation.Comment) ||
            options.InlineElements.Contains(source.Substring(tokens[index].Name.Offset, tokens[index].Name.Length)))
        {
            return;
        }

        if (groups > content)
        {
            var separation = children[content].Separation;
            if (((content == 0) && (separation == ChildSeparation.Comment)) || HasResources(tokens, content, groups))
            {
                return;
            }

            Move(sequence, groups, content);
            Move(gaps, groups - 1, (content > 0) && (separation > children[groups].Separation) ? content - 1 : content);
        }
        else if (groups < content - 1)
        {
            var separation = children[groups + 1].Separation;
            if (separation == ChildSeparation.Comment)
            {
                return;
            }

            Move(sequence, groups, content - 1);
            Move(gaps, groups, (content < children.Count) && (separation > children[content].Separation) ? content - 1 : content - 2);
        }
    }

    private bool HasResources(ReadOnlySpan<XamlToken> tokens, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (XamlNames.GetLocalName(source, tokens[children[i].Index].Name).EndsWith(Resources, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private void Move(ReadOnlySpan<XamlToken> tokens)
    {
        var first = 0;
        while ((first < sequence.Count) && (sequence[first] == first) && (gaps[first] == first))
        {
            first++;
        }

        if (first == sequence.Count)
        {
            return;
        }

        var last = sequence.Count - 1;
        while ((sequence[last] == last) && (gaps[last - 1] == last - 1))
        {
            last--;
        }

        for (var i = first; i <= last; i++)
        {
            if (children[sequence[i]].HasComment && !StartsLine(tokens, i == 0 ? 0 : gaps[i - 1] + 1))
            {
                return;
            }
        }

        moved.Clear();
        for (var i = first; i <= last; i++)
        {
            var child = children[sequence[i]];
            moved.AddRange(order.AsSpan(child.First, child.Last - child.First + 1));
            if (i < last)
            {
                var start = children[gaps[i]].Last + 1;
                moved.AddRange(order.AsSpan(start, children[gaps[i] + 1].First - start));
            }
        }

        moved.CopyTo(order, children[first].First);
        changed = true;
    }

    private bool StartsLine(ReadOnlySpan<XamlToken> tokens, int child)
    {
        ref readonly var previous = ref tokens[children[child].First - 1];
        return (previous.Kind == XamlTokenKind.Text) && source.AsSpan(previous.Range.Offset, previous.Range.Length).ContainsAny('\r', '\n');
    }

    private static void Move(List<int> list, int from, int to)
    {
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
    }

    private static bool IsMarker(ReadOnlySpan<char> comment)
    {
        var text = comment[CommentStart.Length..].TrimStart(" \t\r\n");
        if (text.StartsWith('#') || text.StartsWith(FormatterMarker, StringComparison.Ordinal))
        {
            return true;
        }

        if (text.StartsWith(ReSharperMarker, StringComparison.Ordinal))
        {
            text = text[ReSharperMarker.Length..];
            return text.StartsWith(Restore, StringComparison.Ordinal) || (text.StartsWith(Disable, StringComparison.Ordinal) && !text.StartsWith(DisableOnce, StringComparison.Ordinal));
        }

        text = text.StartsWith(End, StringComparison.OrdinalIgnoreCase) ? text[End.Length..].TrimStart(' ') : text;
        return text.StartsWith(Region, StringComparison.OrdinalIgnoreCase) && !Char.IsLetterOrDigit(text[Region.Length]);
    }
}

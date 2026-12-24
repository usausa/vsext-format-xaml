namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class SetterSorter : IChildComparer
{
    public const string ElementName = "Setter";

    private const string PropertyAttribute = "Property";

    private const string ValueAttribute = "Value";

    private const string TargetNameAttribute = "TargetName";

    private const string TargetAttribute = "Target";

    private readonly string source;

    private readonly int[] ends;

    private readonly AttributeGroupMatcher groups;

    private readonly AttributeGroupMatcher? firstLine;

    private readonly ChildOrder order;

    private readonly List<Setter> setters = [];

    public SetterSorter(string source, int[] ends, FormatterOptions options)
    {
        this.source = source;
        this.ends = ends;
        groups = AttributeGroupMatcher.Create(options.AttributeGroups);
        firstLine = options.FirstLineAttributes.Count > 0 ? AttributeGroupMatcher.Create(options.FirstLineAttributes) : null;
        order = new ChildOrder(this);
    }

    public bool CommentsCoverFollowing => false;

    public void Sort(ReadOnlySpan<XamlToken> tokens, ReadOnlySpan<ChildElement> children, Span<int> sequence, Span<int> gaps, CancellationToken cancellationToken)
    {
        setters.Clear();
        var section = 0;
        foreach (var child in sequence)
        {
            if (!TryRead(tokens, children[child].Index, out var setter))
            {
                setters.Add(setter with { Section = -1 });
                continue;
            }

            if ((setters.Count > 0) && !AreEqual(setters[^1].Target, setter.Target))
            {
                section++;
            }

            setters.Add(setter with { Section = section });
        }

        order.Sort(children, sequence, gaps, cancellationToken);
    }

    public int GetSection(int index) => setters[index].Section;

    public int Compare(int x, int y)
    {
        var left = setters[x];
        var right = setters[y];
        var result = left.HasElement.CompareTo(right.HasElement);
        return result != 0 ? result : left.Key.CompareTo(right.Key);
    }

    public bool KeepsOrder(int x, int y)
    {
        var left = setters[x];
        var right = setters[y];
        return AreEqual(left.Member, right.Member) &&
            AreEqual(left.Prefix, right.Prefix) &&
            ((left.Value.Length == 0) || !AreEqual(left.Value, right.Value));
    }

    private bool TryRead(ReadOnlySpan<XamlToken> tokens, int index, out Setter setter)
    {
        setter = default;
        ref readonly var token = ref tokens[index];
        if (!XamlNames.GetLocalName(source, token.Name).SequenceEqual(ElementName))
        {
            return false;
        }

        var property = default(TextRange);
        var value = default(TextRange);
        var target = default(TextRange);
        var path = default(TextRange);
        foreach (ref readonly var attribute in token.Attributes.AsSpan())
        {
            var content = new TextRange(attribute.Value.Offset + 1, attribute.Value.Length - 2);
            switch (GetText(attribute.Name))
            {
                case PropertyAttribute:
                    property = content;
                    break;
                case ValueAttribute:
                    value = content;
                    break;
                case TargetNameAttribute:
                    target = content;
                    break;
                case TargetAttribute:
                    path = content;
                    break;
            }
        }

        var separator = GetText(path).IndexOf('.');
        if ((property.Length == 0) && (separator >= 0))
        {
            target = new TextRange(path.Offset, separator);
            property = new TextRange(path.Offset + separator + 1, path.Length - separator - 1);
        }

        property = TrimProperty(property);
        var name = GetText(property);
        if (name.IsEmpty || name.ContainsAny('{', '&'))
        {
            return false;
        }

        var prefix = name.IndexOf(':') + 1;
        var member = Math.Max(name.LastIndexOf('.') + 1, prefix);
        setter = new Setter(
            new AttributeSortKey(firstLine?.GetGroup(name) ?? 0, groups.GetRank(name)),
            HasElement(tokens, index),
            target,
            new TextRange(property.Offset, prefix),
            new TextRange(property.Offset + member, property.Length - member),
            value);
        return true;
    }

    private bool HasElement(ReadOnlySpan<XamlToken> tokens, int index)
    {
        for (var i = index + 1; i < ends[index]; i++)
        {
            if (tokens[i].Kind == XamlTokenKind.StartTag)
            {
                return true;
            }
        }

        return false;
    }

    private TextRange TrimProperty(TextRange range)
    {
        var start = range.Offset;
        var end = range.End;
        while ((start < end) && ((source[start] == '(') || Char.IsWhiteSpace(source[start])))
        {
            start++;
        }

        while ((start < end) && ((source[end - 1] == ')') || Char.IsWhiteSpace(source[end - 1])))
        {
            end--;
        }

        return new TextRange(start, end - start);
    }

    private bool AreEqual(TextRange x, TextRange y) => GetText(x).SequenceEqual(GetText(y));

    private ReadOnlySpan<char> GetText(TextRange range) => source.AsSpan(range.Offset, range.Length);

    private readonly record struct Setter(AttributeSortKey Key, bool HasElement, TextRange Target, TextRange Prefix, TextRange Member, TextRange Value)
    {
        public int Section { get; init; }
    }
}

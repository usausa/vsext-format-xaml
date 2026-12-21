namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class AttributeValueFormatter
{
    private const string BindName = "x:Bind";

    private const string DirectivePrefix = "x:";

    private const string SuppressTrimWarnings = "x:SuppressXamlTrimWarnings";

    private const string SetterElement = "Setter";

    private const string PropertyAttribute = "Property";

    private const string ValueAttribute = "Value";

    private readonly List<MarkupExtensionToken> tokens = [];

    private readonly List<MarkupExtensionToken> otherTokens = [];

    private readonly StringBuilder builder = new();

    private readonly StringBuilder otherBuilder = new();

    private readonly bool markupExtensions;

    private readonly bool wrap;

    private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> noWrap;

    private readonly AttributeGroupMatcher? thickness;

    private char[] alignment = [];

    private int alignmentLength;

    private int lineStart;

    private string? lineBreak;

    private AttributeValueFormatter(FormatterOptions options)
    {
        markupExtensions = options.FormatMarkupExtensions;
        wrap = options.FormatMarkupExtensions && (options.WrapMarkupExtensions != MarkupExtensionWrap.None);
        var names = new HashSet<string>(options.NoWrapMarkupExtensions, StringComparer.Ordinal) { BindName };
        noWrap = names.GetAlternateLookup<ReadOnlySpan<char>>();
        thickness = options.ThicknessAttributes.Count > 0 ? AttributeGroupMatcher.Create(options.ThicknessAttributes) : null;
    }

    public static AttributeValueFormatter? Create(FormatterOptions options) =>
        options.FormatMarkupExtensions || (options.ThicknessAttributes.Count > 0) ? new AttributeValueFormatter(options) : null;

    public AttributeValueKind GetKind(string source, in XamlToken token, in XamlAttributeToken attribute)
    {
        if (markupExtensions && MarkupExtensionParser.IsCandidate(GetValue(source, attribute)))
        {
            return AttributeValueKind.MarkupExtension;
        }

        return (thickness is not null) && IsThicknessAttribute(source, token, attribute, thickness) ? AttributeValueKind.Thickness : AttributeValueKind.None;
    }

    public string? Format(string source, in XamlToken token, in XamlAttributeToken attribute, out bool wrappable)
    {
        wrappable = false;
        var value = GetValue(source, attribute);
        switch (GetKind(source, token, attribute))
        {
            case AttributeValueKind.MarkupExtension:
                if (!MarkupExtensionParser.TryParse(value, tokens))
                {
                    return null;
                }

                wrappable = wrap && IsWrappable(source, attribute, value);
                Write(value, null);
                return GetChanged(value);
            case AttributeValueKind.Thickness:
                return ThicknessValue.TryFormat(value, builder) ? GetChanged(value) : null;
            default:
                return null;
        }
    }

    public string? FormatWrapped(string source, in XamlAttributeToken attribute, ReadOnlySpan<char> linePrefix, string wrapLineBreak)
    {
        var value = GetValue(source, attribute);
        if (!MarkupExtensionParser.TryParse(value, tokens))
        {
            return null;
        }

        SetAlignment(linePrefix, source.AsSpan(attribute.Name.Offset, attribute.Value.Offset + 1 - attribute.Name.Offset));
        Write(value, wrapLineBreak);
        return GetChanged(value);
    }

    public bool IsEquivalent(string source, in XamlToken token, in XamlAttributeToken attribute, ReadOnlySpan<char> after)
    {
        var before = GetValue(source, attribute);
        if (before.SequenceEqual(after))
        {
            return true;
        }

        return GetKind(source, token, attribute) switch
        {
            AttributeValueKind.MarkupExtension => MarkupExtensionParser.TryParse(before, tokens) &&
                                                  MarkupExtensionParser.TryParse(after, otherTokens) &&
                                                  MarkupExtensionParser.AreEqual(before, tokens, after, otherTokens),
            AttributeValueKind.Thickness => ThicknessValue.TryFormat(before, builder) &&
                                            ThicknessValue.TryFormat(after, otherBuilder) &&
                                            builder.Equals(otherBuilder),
            _ => false
        };
    }

    private static ReadOnlySpan<char> GetValue(string source, in XamlAttributeToken attribute) =>
        source.AsSpan(attribute.Value.Offset + 1, attribute.Value.Length - 2);

    private static ReadOnlySpan<char> GetText(string source, TextRange range) =>
        source.AsSpan(range.Offset, range.Length);

    private static bool IsThicknessAttribute(string source, in XamlToken token, in XamlAttributeToken attribute, AttributeGroupMatcher matcher)
    {
        var name = GetText(source, attribute.Name);
        if (IsMatch(matcher, name))
        {
            return true;
        }

        if (!name.SequenceEqual(ValueAttribute) || !GetText(source, token.Name).SequenceEqual(SetterElement))
        {
            return false;
        }

        foreach (ref readonly var other in token.Attributes.AsSpan())
        {
            if (GetText(source, other.Name).SequenceEqual(PropertyAttribute))
            {
                return IsMatch(matcher, GetValue(source, other));
            }
        }

        return false;
    }

    private static bool IsMatch(AttributeGroupMatcher matcher, ReadOnlySpan<char> name) =>
        (name.Length > 0) && (matcher.GetGroup(name) < matcher.GroupCount);

    private bool IsWrappable(string source, in XamlAttributeToken attribute, ReadOnlySpan<char> value)
    {
        var root = tokens[0];
        return !noWrap.Contains(value.Slice(root.Offset, root.Length)) &&
               HasMultipleArguments(1) &&
               !GetText(source, attribute.Name).StartsWith(DirectivePrefix, StringComparison.Ordinal) &&
               !value.Contains(SuppressTrimWarnings, StringComparison.Ordinal);
    }

    private bool HasMultipleArguments(int index)
    {
        var count = 0;
        var depth = 0;
        var member = false;
        for (var i = index; i < tokens.Count; i++)
        {
            var kind = tokens[i].Kind;
            if (kind == MarkupExtensionTokenKind.End)
            {
                if (depth == 0)
                {
                    return false;
                }

                depth--;
                continue;
            }

            if ((depth == 0) && !member && (++count > 1))
            {
                return true;
            }

            member = (depth == 0) && (kind == MarkupExtensionTokenKind.Member);
            if (kind == MarkupExtensionTokenKind.Start)
            {
                depth++;
            }
        }

        return false;
    }

    private void SetAlignment(ReadOnlySpan<char> linePrefix, ReadOnlySpan<char> head)
    {
        var length = linePrefix.Length + head.Length;
        if (alignment.Length < length)
        {
            alignment = new char[Math.Max(length, alignment.Length * 2)];
        }

        alignmentLength = 0;
        AppendAlignment(linePrefix);
        AppendAlignment(head);
    }

    private void AppendAlignment(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (c is '\r' or '\n')
            {
                alignmentLength = 0;
            }
            else
            {
                alignment[alignmentLength++] = c == '\t' ? '\t' : ' ';
            }
        }
    }

    private void Write(ReadOnlySpan<char> value, string? wrapLineBreak)
    {
        builder.Clear();
        lineStart = 0;
        lineBreak = wrapLineBreak;
        var index = 0;
        WriteExtension(value, ref index, wrapLineBreak is not null);
    }

    private void WriteExtension(ReadOnlySpan<char> value, ref int index, bool wrapArguments)
    {
        var start = tokens[index++];
        var name = value.Slice(start.Offset, start.Length);
        var align = builder.Length - lineStart + name.Length + 2;
        var wrapped = wrapArguments && !noWrap.Contains(name) && HasMultipleArguments(index);
        builder.Append('{').Append(name);
        var first = true;
        while (tokens[index].Kind != MarkupExtensionTokenKind.End)
        {
            if (first)
            {
                builder.Append(' ');
                first = false;
            }
            else if (wrapped)
            {
                builder.Append(',').Append(lineBreak).Append(alignment, 0, alignmentLength);
                lineStart = builder.Length;
                builder.Append(' ', align);
            }
            else
            {
                builder.Append(", ");
            }

            WriteArgument(value, ref index, wrapped);
        }

        builder.Append('}');
        index++;
    }

    private void WriteArgument(ReadOnlySpan<char> value, ref int index, bool wrapArguments)
    {
        var token = tokens[index];
        if (token.Kind == MarkupExtensionTokenKind.Member)
        {
            builder.Append(value.Slice(token.Offset, token.Length)).Append('=');
            token = tokens[++index];
        }

        if (token.Kind == MarkupExtensionTokenKind.Start)
        {
            WriteExtension(value, ref index, wrapArguments);
            return;
        }

        builder.Append(value.Slice(token.Offset, token.Length));
        index++;
    }

    private string? GetChanged(ReadOnlySpan<char> value) =>
        builder.Equals(value) ? null : builder.ToString();
}

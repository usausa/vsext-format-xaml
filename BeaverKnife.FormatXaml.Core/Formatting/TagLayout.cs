namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Runtime.InteropServices;
using System.Text;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal static class TagLayout
{
    private const int CancellationInterval = 1024;

    private const string Space = " ";

    private const string EmptyElementClose = "/>";

    private const string SpacedEmptyElementClose = " />";

    private const string StringElement = "String";

    public static List<TextEdit> CreateEdits(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, string lineBreak, CancellationToken cancellationToken)
    {
        var edits = new List<TextEdit>();
        var context = new LayoutContext(
            options,
            lineBreak,
            options.IndentStyle == IndentStyle.Tab ? "\t" : new string(' ', options.IndentSize),
            options.NoWrapElements.Count > 0 ? new HashSet<string>(options.NoWrapElements, StringComparer.Ordinal) : null,
            (options.AttributeGroups.Count > 0) && (options.SeparateAttributeGroups || options.SeparateCatchAllAttributes || options.SortAttributes) ? AttributeGroupMatcher.Create(options.AttributeGroups) : null,
            options.FirstLineAttributes.Count > 0 ? AttributeGroupMatcher.Create(options.FirstLineAttributes) : null,
            AttributeValueFormatter.Create(options));
        var elementLayout = ElementLayout.Create(source, tokens, options, context.LineBreak, context.IndentUnit, cancellationToken);
        var commentPadding = options.CommentPadding is { } padding ? new string(' ', padding) : null;
        var root = options.RootElementWrap != RootElementWrap.Default ? FindRoot(tokens) : -1;
        for (var i = 0; i < tokens.Length; i++)
        {
            if ((i % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            elementLayout?.AddEdits(tokens, i, edits);

            ref readonly var token = ref tokens[i];
            if (token.IsProtected)
            {
                continue;
            }

            switch (token.Kind)
            {
                case XamlTokenKind.StartTag:
                    AddEdits(source, in token, GetCollapseEnd(source, tokens, i, options.CollapseEmptyElements), i == root ? options.RootElementWrap : RootElementWrap.Default, context, edits);
                    break;
                case XamlTokenKind.EndTag:
                    AddEndTagEdit(in token, edits);
                    break;
                case XamlTokenKind.Comment when options.IndentComments && CommentLayout.IsMultiLine(source, in token):
                    CommentLayout.AddIndentEdits(source, in token, GetOutputLinePrefix(source, token.Range.Offset, edits, context), options, edits);
                    break;
                case XamlTokenKind.Comment when commentPadding is not null:
                    CommentLayout.AddPaddingEdits(source, in token, commentPadding, edits);
                    break;
            }
        }

        return edits;
    }

    private static int FindRoot(ReadOnlySpan<XamlToken> tokens)
    {
        for (var i = 0; i < tokens.Length; i++)
        {
            if (tokens[i].Kind == XamlTokenKind.StartTag)
            {
                return i;
            }
        }

        return -1;
    }

    private static int GetCollapseEnd(string source, ReadOnlySpan<XamlToken> tokens, int index, CollapseEmptyElements mode)
    {
        if (tokens[index].IsEmptyElement || (mode == CollapseEmptyElements.None))
        {
            return -1;
        }

        var next = index + 1;
        if ((mode == CollapseEmptyElements.Whitespace) &&
            (next < tokens.Length) &&
            (tokens[next].Kind == XamlTokenKind.Text) &&
            !tokens[next].IsProtected &&
            ElementLayout.IsWhitespace(source, tokens[next].Range))
        {
            next++;
        }

        return (next < tokens.Length) && (tokens[next].Kind == XamlTokenKind.EndTag) && !XamlNames.GetLocalName(source, tokens[index].Name).SequenceEqual(StringElement) ? tokens[next].Range.End : -1;
    }

    private static void AddEdits(string source, in XamlToken token, int collapseEnd, RootElementWrap rootWrap, LayoutContext context, List<TextEdit> edits)
    {
        var options = context.Options;
        var attributes = token.Attributes.AsSpan();
        var groups = context.Groups;
        var formatter = context.ValueFormatter;
        var values = formatter is not null ? FormatValues(source, token, attributes, formatter, context) : null;
        var ranks = (groups is not null) && options.SortAttributes ? GetRanks(source, attributes, groups, context) : null;
        var firstLineCount = context.FirstLine is { } firstLine ? GetFirstLineCount(source, attributes, firstLine, context) : 0;
        var order = SortAttributes(source, attributes, ranks, firstLineCount > 0 ? context.FirstLineRanks : null, context) ? context.Order : null;

        var linePrefix = ReadOnlySpan<char>.Empty;
        var tagStart = source.AsSpan(token.Range.Offset, token.Name.End - token.Range.Offset);
        var continuation = Space;
        var continuationColumn = 0;
        var column = 0;
        var wrap = false;
        if (IsWrapTarget(source, token, attributes.Length, rootWrap, context))
        {
            linePrefix = GetOutputLinePrefix(source, token.Range.Offset, edits, context);
            column = Measure(Measure(0, linePrefix, options.TabWidth, false), tagStart, options.TabWidth, false);
            wrap = (rootWrap == RootElementWrap.Always) || (attributes.Length > options.MaxAttributesOnOneLine) || IsLong(source, attributes, order, values, column, context);
        }

        if (wrap)
        {
            continuation = GetContinuation(source, token, context, linePrefix, firstLineCount > 0);
            continuationColumn = Measure(0, continuation.AsSpan(context.LineBreak.Length), options.TabWidth, false);
            if ((groups is not null) && (ranks is null))
            {
                ranks = GetRanks(source, attributes, groups, context);
            }
        }

        var builder = order is not null ? context.Builder.Clear() : null;
        var wrapped = false;
        var onLine = 0;
        var previousGroup = -1;
        var previousOwnLine = false;
        var previousEnd = token.Name.End;
        for (var i = 0; i < attributes.Length; i++)
        {
            var index = order?[i] ?? i;
            ref readonly var attribute = ref attributes[index];
            var value = values?[index].Text;
            var text = GetAttributeText(source, attribute, value, context);
            var separator = Space;
            if (wrap)
            {
                var group = ranks?[index].Group ?? 0;
                var multiLine = (values is not null) && values[index].Wrappable && IsMultiLine(i, firstLineCount, column, continuationColumn, text, options);
                var ownLine = multiLine ||
                              (options.SeparateMarkupExtensions && IsMarkupExtension(source, attribute.Value)) ||
                              (options.SeparateCatchAllAttributes && (ranks?[index].CatchAll ?? true));
                var breakBefore = IsBreakBefore(i, firstLineCount, onLine, group, previousGroup, ownLine || previousOwnLine, column, text, options);
                if (multiLine)
                {
                    var prefix = breakBefore ? continuation : context.InternAlignment(linePrefix, tagStart);
                    value = formatter!.FormatWrapped(source, attribute, prefix.AsSpan(context.LineBreak.Length), context.LineBreak);
                    text = GetAttributeText(source, attribute, value, context);
                    wrapped = true;
                }

                if (breakBefore)
                {
                    separator = continuation;
                    wrapped = true;
                    column = Measure(continuationColumn, text, options.TabWidth, false);
                    onLine = 1;
                }
                else
                {
                    column = Measure(column + 1, text, options.TabWidth, false);
                    onLine++;
                }

                previousGroup = group;
                previousOwnLine = ownLine;
            }

            if (builder is not null)
            {
                builder.Append(separator).Append(text);
            }
            else
            {
                AddEdit(source, previousEnd, attribute.Range.Offset, separator, edits);
                AddEqualsEdits(source, in attribute, edits);
                if (value is not null)
                {
                    edits.Add(new TextEdit(attribute.Value.Offset + 1, attribute.Value.Length - 2, value));
                }

                previousEnd = attribute.Range.End;
            }
        }

        var collapse = collapseEnd >= 0;
        var end = collapse ? collapseEnd : token.Range.End - (token.IsEmptyElement ? 2 : 1);
        string closing;
        if (wrapped && options.ClosingBracketOnNewLine)
        {
            closing = context.Intern(context.LineBreak, GetIndent(linePrefix), collapse ? EmptyElementClose : string.Empty);
        }
        else if (collapse)
        {
            closing = options.SpaceBeforeClosingSlash ? SpacedEmptyElementClose : EmptyElementClose;
        }
        else
        {
            closing = token.IsEmptyElement && options.SpaceBeforeClosingSlash ? Space : string.Empty;
        }

        if (builder is not null)
        {
            builder.Append(closing);
            edits.Add(new TextEdit(token.Name.End, end - token.Name.End, builder.ToString()));
            return;
        }

        AddEdit(source, previousEnd, end, closing, edits);
    }

    private static FormattedValue[]? FormatValues(string source, in XamlToken token, ReadOnlySpan<XamlAttributeToken> attributes, AttributeValueFormatter formatter, LayoutContext context)
    {
        context.EnsureCapacity(attributes.Length);
        var values = context.Values;
        var used = false;
        for (var i = 0; i < attributes.Length; i++)
        {
            var text = formatter.Format(source, token, attributes[i], out var wrappable);
            values[i] = new FormattedValue(text, wrappable);
            used |= (text is not null) || wrappable;
        }

        return used ? values : null;
    }

    private static ReadOnlySpan<char> GetAttributeText(string source, in XamlAttributeToken attribute, string? value, LayoutContext context)
    {
        if ((value is null) && !HasSpaceAroundEquals(attribute))
        {
            return source.AsSpan(attribute.Range.Offset, attribute.Range.Length);
        }

        var name = source.AsSpan(attribute.Name.Offset, attribute.Name.Length);
        var content = value is null ? source.AsSpan(attribute.Value.Offset + 1, attribute.Value.Length - 2) : value.AsSpan();
        var buffer = context.GetAttributeBuffer(name.Length + content.Length + 3);
        name.CopyTo(buffer);
        buffer[name.Length] = '=';
        buffer[name.Length + 1] = source[attribute.Value.Offset];
        content.CopyTo(buffer[(name.Length + 2)..]);
        buffer[^1] = source[attribute.Value.End - 1];
        return buffer;
    }

    private static bool HasSpaceAroundEquals(in XamlAttributeToken attribute) =>
        attribute.Value.Offset != attribute.Name.End + 1;

    private static AttributeRank[] GetRanks(string source, ReadOnlySpan<XamlAttributeToken> attributes, AttributeGroupMatcher groups, LayoutContext context)
    {
        context.EnsureCapacity(attributes.Length);
        var ranks = context.Ranks;
        for (var i = 0; i < attributes.Length; i++)
        {
            ranks[i] = groups.GetRank(source.AsSpan(attributes[i].Name.Offset, attributes[i].Name.Length));
        }

        return ranks;
    }

    private static int GetFirstLineCount(string source, ReadOnlySpan<XamlAttributeToken> attributes, AttributeGroupMatcher firstLine, LayoutContext context)
    {
        context.EnsureCapacity(attributes.Length);
        var ranks = context.FirstLineRanks;
        var count = 0;
        for (var i = 0; i < attributes.Length; i++)
        {
            ranks[i] = firstLine.GetGroup(source.AsSpan(attributes[i].Name.Offset, attributes[i].Name.Length));
            if (ranks[i] < firstLine.GroupCount)
            {
                count++;
            }
        }

        return count;
    }

    private static bool SortAttributes(string source, ReadOnlySpan<XamlAttributeToken> attributes, AttributeRank[]? ranks, int[]? firstLineRanks, LayoutContext context)
    {
        if ((attributes.Length < 2) || ((ranks is null) && (firstLineRanks is null)))
        {
            return false;
        }

        var order = context.Order;
        var keys = context.SortKeys;
        var byName = (ranks is not null) && context.Options.SortAttributesByName;
        var changed = false;
        for (var i = 0; i < attributes.Length; i++)
        {
            keys[i] = new AttributeSortKey(firstLineRanks?[i] ?? 0, ranks?[i] ?? default);
            var j = i;
            while ((j > 0) && (Compare(source, attributes, keys, order[j - 1], i, byName) > 0))
            {
                order[j] = order[j - 1];
                j--;
            }

            order[j] = i;
            changed |= j != i;
        }

        return changed;
    }

    private static int Compare(string source, ReadOnlySpan<XamlAttributeToken> attributes, AttributeSortKey[] keys, int x, int y, bool byName)
    {
        var result = keys[x].CompareTo(keys[y]);
        if ((result == 0) && byName)
        {
            result = source.AsSpan(attributes[x].Name.Offset, attributes[x].Name.Length).SequenceCompareTo(source.AsSpan(attributes[y].Name.Offset, attributes[y].Name.Length));
        }

        return result;
    }

    private static bool IsWrapTarget(string source, in XamlToken token, int count, RootElementWrap rootWrap, LayoutContext context)
    {
        var options = context.Options;
        return rootWrap switch
        {
            RootElementWrap.Always => count > 0,
            RootElementWrap.Never => false,
            _ => (options.WrapMode == WrapMode.Attributes) &&
                 ((count > options.MaxAttributesOnOneLine) || (options.WrapLongElements && (count > 0))) &&
                 !IsNoWrapElement(source, token, context)
        };
    }

    private static bool IsNoWrapElement(string source, in XamlToken token, LayoutContext context) =>
        context.NoWrapElements?.Contains(source.AsSpan(token.Name.Offset, token.Name.Length)) ?? false;

    private static bool IsLong(string source, ReadOnlySpan<XamlAttributeToken> attributes, int[]? order, FormattedValue[]? values, int column, LayoutContext context)
    {
        var options = context.Options;
        if (!options.WrapLongElements || (options.MaxLineLength is not { } maxLength))
        {
            return false;
        }

        for (var i = 0; i < attributes.Length; i++)
        {
            var index = order?[i] ?? i;
            var text = GetAttributeText(source, attributes[index], values?[index].Text, context);
            if (Measure(column + 1, text, options.TabWidth, true) > maxLength)
            {
                return true;
            }

            column = Measure(column + 1, text, options.TabWidth, false);
        }

        return false;
    }

    private static bool IsMarkupExtension(string source, TextRange value) =>
        (value.Length > 3) && (source[value.Offset + 1] == '{') && (source[value.Offset + 2] != '}');

    private static bool IsMultiLine(int index, int firstLineCount, int column, int continuationColumn, ReadOnlySpan<char> text, FormatterOptions options)
    {
        if ((index < firstLineCount) && ((index > 0) || (firstLineCount > 1)))
        {
            return false;
        }

        if (options.WrapMarkupExtensions == MarkupExtensionWrap.Always)
        {
            return true;
        }

        var start = (index == 0) && ((firstLineCount > 0) || options.FirstAttributeOnSameLine) ? column + 1 : continuationColumn;
        return (options.MaxLineLength is { } maxLength) && (Measure(start, text, options.TabWidth, false) > maxLength);
    }

    private static bool IsBreakBefore(int index, int firstLineCount, int onLine, int group, int previousGroup, bool separate, int column, ReadOnlySpan<char> text, FormatterOptions options)
    {
        if (index <= firstLineCount)
        {
            return (firstLineCount > 0) ? (index == firstLineCount) : !options.FirstAttributeOnSameLine;
        }

        if ((index == 1) && options.FirstAttributeOnSameLine && !options.FillFirstLine)
        {
            return true;
        }

        return separate ||
               ((options.MaxAttributesPerLine is { } perLine) && (onLine >= perLine)) ||
               (options.SeparateAttributeGroups && (group != previousGroup)) ||
               ((options.MaxLineLength is { } maxLength) && (Measure(column + 1, text, options.TabWidth, true) > maxLength));
    }

    internal static int Measure(int column, ReadOnlySpan<char> text, int tabWidth, bool firstLineOnly)
    {
        foreach (var c in text)
        {
            if (c is '\r' or '\n')
            {
                if (firstLineOnly)
                {
                    break;
                }

                column = 0;
            }
            else if (c == '\t')
            {
                column += tabWidth - (column % tabWidth);
            }
            else
            {
                column++;
            }
        }

        return column;
    }

    private static string GetContinuation(string source, in XamlToken token, LayoutContext context, ReadOnlySpan<char> linePrefix, bool firstLine)
    {
        if ((context.Options.AttributeIndent == AttributeIndent.Align) && (context.Options.FirstAttributeOnSameLine || firstLine))
        {
            return context.InternAlignment(linePrefix, source.AsSpan(token.Range.Offset, token.Name.End - token.Range.Offset));
        }

        return context.Intern(context.LineBreak, GetIndent(linePrefix), context.IndentUnit);
    }

    private static ReadOnlySpan<char> GetOutputLinePrefix(string source, int offset, List<TextEdit> list, LayoutContext context)
    {
        var edits = CollectionsMarshal.AsSpan(list);
        var parts = context.Parts;
        parts.Clear();
        var position = offset;
        var length = 0;
        for (var i = edits.Length - 1; ; i--)
        {
            var segmentStart = i >= 0 ? edits[i].Offset + edits[i].Length : 0;
            var lineBreak = source.AsSpan(segmentStart, position - segmentStart).LastIndexOfAny('\r', '\n');
            if (lineBreak >= 0)
            {
                parts.Add((source, segmentStart + lineBreak + 1, position - segmentStart - lineBreak - 1));
                length += position - segmentStart - lineBreak - 1;
                break;
            }

            parts.Add((source, segmentStart, position - segmentStart));
            length += position - segmentStart;
            if (i < 0)
            {
                break;
            }

            var replacement = edits[i].Replacement;
            var replacementBreak = replacement.AsSpan().LastIndexOfAny('\r', '\n');
            if (replacementBreak >= 0)
            {
                parts.Add((replacement, replacementBreak + 1, replacement.Length - replacementBreak - 1));
                length += replacement.Length - replacementBreak - 1;
                break;
            }

            parts.Add((replacement, 0, replacement.Length));
            length += replacement.Length;
            position = edits[i].Offset;
        }

        var buffer = context.GetLinePrefixBuffer(length);
        var written = 0;
        for (var i = parts.Count - 1; i >= 0; i--)
        {
            parts[i].Text.AsSpan(parts[i].Offset, parts[i].Length).CopyTo(buffer.AsSpan(written));
            written += parts[i].Length;
        }

        return buffer.AsSpan(0, length);
    }

    private static void AddEndTagEdit(in XamlToken token, List<TextEdit> edits)
    {
        var start = token.Name.End;
        var end = token.Range.End - 1;
        if ((start == end) || ((edits.Count > 0) && (edits[^1].Offset + edits[^1].Length > token.Range.Offset)))
        {
            return;
        }

        edits.Add(new TextEdit(start, end - start, string.Empty));
    }

    private static void AddEqualsEdits(string source, in XamlAttributeToken attribute, List<TextEdit> edits)
    {
        if (!HasSpaceAroundEquals(attribute))
        {
            return;
        }

        var index = source.IndexOf('=', attribute.Name.End);
        AddEdit(source, attribute.Name.End, index, string.Empty, edits);
        AddEdit(source, index + 1, attribute.Value.Offset, string.Empty, edits);
    }

    private static void AddEdit(string source, int start, int end, string replacement, List<TextEdit> edits)
    {
        if (source.AsSpan(start, end - start).SequenceEqual(replacement))
        {
            return;
        }

        edits.Add(new TextEdit(start, end - start, replacement));
    }

    private static ReadOnlySpan<char> GetIndent(ReadOnlySpan<char> linePrefix) =>
        linePrefix[..^linePrefix.TrimStart(" \t").Length];

    private readonly record struct FormattedValue(string? Text, bool Wrappable);

    private sealed class LayoutContext
    {
        private readonly HashSet<string> strings = new(StringComparer.Ordinal);

        private readonly HashSet<string>.AlternateLookup<ReadOnlySpan<char>> stringLookup;

        private char[] linePrefixBuffer = [];

        private char[] attributeBuffer = [];

        private char[] scratch = [];

        public LayoutContext(FormatterOptions options, string lineBreak, string indentUnit, HashSet<string>? noWrapElements, AttributeGroupMatcher? groups, AttributeGroupMatcher? firstLine, AttributeValueFormatter? valueFormatter)
        {
            Options = options;
            LineBreak = lineBreak;
            IndentUnit = indentUnit;
            NoWrapElements = noWrapElements?.GetAlternateLookup<ReadOnlySpan<char>>();
            Groups = groups;
            FirstLine = firstLine;
            ValueFormatter = valueFormatter;
            stringLookup = strings.GetAlternateLookup<ReadOnlySpan<char>>();
        }

        public FormatterOptions Options { get; }

        public string LineBreak { get; }

        public string IndentUnit { get; }

        public HashSet<string>.AlternateLookup<ReadOnlySpan<char>>? NoWrapElements { get; }

        public AttributeGroupMatcher? Groups { get; }

        public AttributeGroupMatcher? FirstLine { get; }

        public AttributeValueFormatter? ValueFormatter { get; }

        public StringBuilder Builder { get; } = new();

        public List<(string Text, int Offset, int Length)> Parts { get; } = [];

        public AttributeRank[] Ranks { get; private set; } = [];

        public int[] FirstLineRanks { get; private set; } = [];

        public AttributeSortKey[] SortKeys { get; private set; } = [];

        public int[] Order { get; private set; } = [];

        public FormattedValue[] Values { get; private set; } = [];

        public void EnsureCapacity(int length)
        {
            if (Order.Length < length)
            {
                Ranks = new AttributeRank[length];
                FirstLineRanks = new int[length];
                SortKeys = new AttributeSortKey[length];
                Order = new int[length];
                Values = new FormattedValue[length];
            }
        }

        public char[] GetLinePrefixBuffer(int length)
        {
            if (linePrefixBuffer.Length < length)
            {
                linePrefixBuffer = new char[Math.Max(length, linePrefixBuffer.Length * 2)];
            }

            return linePrefixBuffer;
        }

        public Span<char> GetAttributeBuffer(int length)
        {
            if (attributeBuffer.Length < length)
            {
                attributeBuffer = new char[Math.Max(length, attributeBuffer.Length * 2)];
            }

            return attributeBuffer.AsSpan(0, length);
        }

        public string Intern(ReadOnlySpan<char> first, ReadOnlySpan<char> second, ReadOnlySpan<char> third)
        {
            var buffer = GetScratch(first.Length + second.Length + third.Length);
            first.CopyTo(buffer);
            second.CopyTo(buffer[first.Length..]);
            third.CopyTo(buffer[(first.Length + second.Length)..]);
            return Intern(buffer);
        }

        public string InternAlignment(ReadOnlySpan<char> linePrefix, ReadOnlySpan<char> tagStart)
        {
            var buffer = GetScratch(LineBreak.Length + linePrefix.Length + tagStart.Length + Space.Length);
            LineBreak.CopyTo(buffer);
            var offset = LineBreak.Length;
            foreach (var c in linePrefix)
            {
                buffer[offset++] = c == '\t' ? '\t' : ' ';
            }

            foreach (var c in tagStart)
            {
                buffer[offset++] = c == '\t' ? '\t' : ' ';
            }

            buffer[offset] = ' ';
            return Intern(buffer);
        }

        private Span<char> GetScratch(int length)
        {
            if (scratch.Length < length)
            {
                scratch = new char[Math.Max(length, scratch.Length * 2)];
            }

            return scratch.AsSpan(0, length);
        }

        private string Intern(ReadOnlySpan<char> text)
        {
            if (!stringLookup.TryGetValue(text, out var value))
            {
                value = text.ToString();
                strings.Add(value);
            }

            return value;
        }
    }
}

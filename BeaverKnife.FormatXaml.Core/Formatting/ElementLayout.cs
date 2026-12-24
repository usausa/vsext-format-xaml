namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal sealed class ElementLayout
{
    private const int CancellationInterval = 1024;

    private readonly string source;

    private readonly FormatterOptions options;

    private readonly string lineBreak;

    private readonly string indentUnit;

    private readonly int maxLineBreaks;

    private readonly int trimDepth;

    private readonly InlineElementSet? inlineElements;

    private readonly ElementContent[]? contents;

    private readonly List<string> indents = [string.Empty];

    private readonly List<string> breakIndents = [];

    private readonly Stack<Element> elements = new();

    private readonly StringBuilder builder = new();

    private ElementLayout(string source, FormatterOptions options, string lineBreak, string indentUnit, ElementContent[]? contents)
    {
        this.source = source;
        this.options = options;
        this.lineBreak = lineBreak;
        this.indentUnit = indentUnit;
        this.contents = contents;
        maxLineBreaks = options.MaxBlankLines is { } maxBlankLines and < Int32.MaxValue ? maxBlankLines + 1 : Int32.MaxValue;
        trimDepth = options.TrimBlankLines switch
        {
            TrimBlankLines.All => 1,
            TrimBlankLines.Nested => 2,
            _ => Int32.MaxValue
        };
        inlineElements = options.BreakElements && (options.InlineElements.Count > 0) ? new InlineElementSet(options.InlineElements) : null;
    }

    public static ElementLayout? Create(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, string lineBreak, string indentUnit, CancellationToken cancellationToken)
    {
        if (!options.IndentElements && !options.BreakElements && (options.MaxBlankLines is null) && (options.TrimBlankLines == TrimBlankLines.None))
        {
            return null;
        }

        var contents = options.BreakElements ? FindContents(source, tokens, cancellationToken) : null;
        return new ElementLayout(source, options, lineBreak, indentUnit, contents);
    }

    public void AddEdits(ReadOnlySpan<XamlToken> tokens, int index, List<TextEdit> edits)
    {
        ref readonly var token = ref tokens[index];
        if (token.Kind == XamlTokenKind.Text)
        {
            return;
        }

        AddGapEdit(tokens, index, edits);

        if ((token.Kind == XamlTokenKind.StartTag) && !token.IsEmptyElement)
        {
            var isInline = (elements.Count > 0) && elements.Peek().IsInline;
            elements.Push(new Element(index, isInline || (inlineElements?.Contains(source, token.Name) ?? false), XamlNames.IsString(XamlNames.GetLocalName(source, token.Name))));
        }
        else if (token.Kind == XamlTokenKind.EndTag)
        {
            elements.Pop();
        }
    }

    private static ElementContent[] FindContents(string source, ReadOnlySpan<XamlToken> tokens, CancellationToken cancellationToken)
    {
        var result = new ElementContent[tokens.Length];
        var parents = new Stack<int>();
        for (var i = 0; i < tokens.Length; i++)
        {
            if ((i % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            ref readonly var token = ref tokens[i];
            if (token.Kind == XamlTokenKind.EndTag)
            {
                parents.Pop();
                continue;
            }

            if (parents.TryPeek(out var parent))
            {
                result[parent] |= GetContent(source, tokens, i);
            }

            if ((token.Kind == XamlTokenKind.StartTag) && !token.IsEmptyElement)
            {
                parents.Push(i);
            }
        }

        return result;
    }

    private static ElementContent GetContent(string source, ReadOnlySpan<XamlToken> tokens, int index) =>
        tokens[index].Kind switch
        {
            XamlTokenKind.StartTag => IsTrimmedString(source, tokens, index) ? ElementContent.Text : ElementContent.Breakable,
            XamlTokenKind.Text => IsWhitespace(source, tokens[index].Range) ? ElementContent.Breakable : ElementContent.Text,
            XamlTokenKind.CData => ElementContent.Text,
            _ => ElementContent.None
        };

    private static bool IsTrimmedString(string source, ReadOnlySpan<XamlToken> tokens, int index)
    {
        ref readonly var token = ref tokens[index];
        if (token.IsEmptyElement || !token.Attributes.IsEmpty || !XamlNames.IsString(XamlNames.GetLocalName(source, token.Name)))
        {
            return false;
        }

        ref readonly var content = ref tokens[index + 1];
        var start = source[content.Range.Offset];
        return content.Kind == XamlTokenKind.Text ? XmlWhitespace.IsWhitespace(start) || (start == '&') : content.Kind != XamlTokenKind.EndTag;
    }

    internal static bool IsWhitespace(string source, TextRange range) =>
        XmlWhitespace.IsWhitespace(source.AsSpan(range.Offset, range.Length));

    private void AddGapEdit(ReadOnlySpan<XamlToken> tokens, int index, List<TextEdit> edits)
    {
        ref readonly var token = ref tokens[index];
        var end = token.Range.Offset;
        int start;
        int previous;
        if ((index > 0) && (tokens[index - 1].Kind == XamlTokenKind.Text))
        {
            ref readonly var text = ref tokens[index - 1];
            if (!IsWhitespace(source, text.Range))
            {
                return;
            }

            start = text.Range.Offset;
            previous = index - 2;
        }
        else
        {
            start = end;
            previous = index - 1;
        }

        Element? parent = elements.Count > 0 ? elements.Peek() : null;
        if (token.IsExcluded || ((parent is { } fixedParent) && (fixedParent.IsString || tokens[fixedParent.Index].IsPreserved)))
        {
            return;
        }

        if ((token.Kind == XamlTokenKind.EndTag) && (previous >= 0) && (tokens[previous].Kind == XamlTokenKind.StartTag) && !tokens[previous].IsEmptyElement)
        {
            return;
        }

        var whitespace = source.AsSpan(start, end - start);
        var depth = token.Kind == XamlTokenKind.EndTag ? elements.Count - 1 : elements.Count;
        builder.Clear();
        if (previous < 0)
        {
            if (!options.IndentElements)
            {
                return;
            }
        }
        else if (whitespace.ContainsAny('\r', '\n'))
        {
            if (!Normalize(whitespace, depth, IsTrimmed(in tokens[previous], in token) ? 1 : maxLineBreaks))
            {
                return;
            }
        }
        else if (IsBreak(parent, in tokens[previous], in token))
        {
            builder.Append(GetBreakIndent(depth));
        }
        else
        {
            return;
        }

        if (!builder.Equals(whitespace))
        {
            var breakIndent = GetBreakIndent(depth);
            edits.Add(new TextEdit(start, end - start, builder.Equals(breakIndent.AsSpan()) ? breakIndent : builder.ToString()));
        }
    }

    private bool IsTrimmed(in XamlToken previous, in XamlToken token) =>
        (elements.Count >= trimDepth) &&
        ((token.Kind == XamlTokenKind.EndTag) || ((previous.Kind == XamlTokenKind.StartTag) && !previous.IsEmptyElement));

    private bool Normalize(ReadOnlySpan<char> whitespace, int depth, int limit)
    {
        var lineBreaks = 0;
        var lastEnd = 0;
        for (var i = 0; i < whitespace.Length; i++)
        {
            var c = whitespace[i];
            if (c is not ('\r' or '\n'))
            {
                continue;
            }

            var length = (c == '\r') && (i + 1 < whitespace.Length) && (whitespace[i + 1] == '\n') ? 2 : 1;
            if (lineBreaks < limit)
            {
                if (options.EndOfLine is null)
                {
                    builder.Append(whitespace.Slice(i, length));
                }
                else
                {
                    builder.Append(lineBreak);
                }
            }

            lineBreaks++;
            i += length - 1;
            lastEnd = i + 1;
        }

        if (!options.IndentElements && (lineBreaks <= limit))
        {
            return false;
        }

        if (options.IndentElements)
        {
            builder.Append(GetIndent(depth));
        }
        else
        {
            builder.Append(whitespace[lastEnd..]);
        }

        return true;
    }

    private bool IsBreak(Element? parent, in XamlToken previous, in XamlToken token)
    {
        if (!options.BreakElements)
        {
            return false;
        }

        if ((parent is { } element) && (element.IsInline || (contents![element.Index] != ElementContent.Breakable)))
        {
            return false;
        }

        return !((token.Kind == XamlTokenKind.Comment) &&
                 ((previous.Kind == XamlTokenKind.EndTag) || ((previous.Kind == XamlTokenKind.StartTag) && previous.IsEmptyElement)));
    }

    private string GetIndent(int depth)
    {
        while (indents.Count <= depth)
        {
            indents.Add(indents[^1] + indentUnit);
        }

        return indents[depth];
    }

    private string GetBreakIndent(int depth)
    {
        while (breakIndents.Count <= depth)
        {
            breakIndents.Add(lineBreak + GetIndent(breakIndents.Count));
        }

        return breakIndents[depth];
    }

    private readonly record struct Element(int Index, bool IsInline, bool IsString);
}

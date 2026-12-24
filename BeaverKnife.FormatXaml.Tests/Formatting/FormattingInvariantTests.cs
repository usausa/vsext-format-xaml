namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text.RegularExpressions;

using BeaverKnife.FormatXaml.Core.Fixtures;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class FormattingInvariantTests
{
    private static readonly Dictionary<string, Func<FormatterOptions, FormatterOptions>> Variants = new(StringComparer.Ordinal)
    {
        ["default"] = static x => x,
        ["none"] = static x => x with { WrapMode = WrapMode.None },
        ["nextLine"] = static x => x with { FirstAttributeOnSameLine = false },
        ["indent"] = static x => x with { AttributeIndent = AttributeIndent.Indent },
        ["unlimited"] = static x => x with { MaxAttributesPerLine = null },
        ["perLine3"] = static x => x with { MaxAttributesOnOneLine = 0, MaxAttributesPerLine = 3 },
        ["markupExtensions"] = static x => x with { MaxAttributesOnOneLine = 0, MaxAttributesPerLine = 3, FillFirstLine = true, SeparateMarkupExtensions = true },
        ["longElements"] = static x => x with { MaxAttributesOnOneLine = 4, MaxAttributesPerLine = null, MaxLineLength = 60, WrapLongElements = true },
        ["firstLine"] = static x => x with { FirstLineAttributes = ["x:Key", "x:Name", "Grid.*"] },
        ["firstLineNextLine"] = static x => x with { FirstAttributeOnSameLine = false, MaxAttributesPerLine = null, FirstLineAttributes = ["Name", "Text", "Content"] },
        ["tab"] = static x => x with { IndentStyle = IndentStyle.Tab },
        ["noElementLayout"] = static x => x with { IndentElements = false, BreakElements = false, MaxBlankLines = null },
        ["noBlankLines"] = static x => x with { MaxBlankLines = 0 },
        ["trimNested"] = static x => x with { TrimBlankLines = TrimBlankLines.Nested },
        ["trimAll"] = static x => x with { IndentElements = false, BreakElements = false, MaxBlankLines = null, TrimBlankLines = TrimBlankLines.All },
        ["noInline"] = static x => x with { InlineElements = [] },
        ["noCollapse"] = static x => x with { CollapseEmptyElements = CollapseEmptyElements.None },
        ["collapseWhitespace"] = static x => x with { CollapseEmptyElements = CollapseEmptyElements.Whitespace },
        ["commentPadding0"] = static x => x with { CommentPadding = 0 },
        ["commentPadding2"] = static x => x with { CommentPadding = 2 },
        ["noIndentComments"] = static x => x with { IndentComments = false },
        ["indentCommentsTab"] = static x => x with { IndentStyle = IndentStyle.Tab, CommentPadding = 1, IndentComments = true, EndOfLine = EndOfLine.CrLf },
        ["rootAlways"] = static x => x with { RootElementWrap = RootElementWrap.Always },
        ["rootNever"] = static x => x with { RootElementWrap = RootElementWrap.Never },
        ["lf"] = static x => x with { EndOfLine = EndOfLine.Lf, InsertFinalNewline = true },
        ["crlf"] = static x => x with { EndOfLine = EndOfLine.CrLf, InsertFinalNewline = false },
        ["formatMarkupExtensions"] = static x => x with { FormatMarkupExtensions = true },
        ["wrapMarkupExtensions"] = static x => x with { MaxAttributesOnOneLine = 0, FormatMarkupExtensions = true, WrapMarkupExtensions = MarkupExtensionWrap.Always, NoWrapMarkupExtensions = [] },
        ["wrapLongMarkupExtensions"] = static x => x with { IndentStyle = IndentStyle.Tab, AttributeIndent = AttributeIndent.Indent, FirstLineAttributes = ["x:Name", "Grid.*"], MaxLineLength = 60, FormatMarkupExtensions = true, WrapMarkupExtensions = MarkupExtensionWrap.LongLines },
        ["valuesCrLf"] = static x => x with { EndOfLine = EndOfLine.CrLf, FormatMarkupExtensions = true, WrapMarkupExtensions = MarkupExtensionWrap.Always, ThicknessAttributes = ["Margin", "Padding", "*Thickness"] },
        ["childElements"] = static x => x with { AttributeGroups = ["Grid.*", "Width, Height, *Request", "Margin, Padding", "*"], SortGridChildren = true, SortSetters = true, VisualStatesBeforeContent = true },
        ["childElementsNoBlankLines"] = static x => x with { MaxBlankLines = 0, AttributeGroups = ["*", "Margin, Padding", "Opacity"], SortGridChildren = true, SortSetters = true, VisualStatesBeforeContent = true }
    };

    public static TheoryData<string, string> Cases
    {
        get
        {
            var data = new TheoryData<string, string>();
            foreach (var name in FixtureCase.Discover().Select(static x => x.Data))
            {
                if (FixtureCase.Load(name).Status != FormatStatus.Success)
                {
                    continue;
                }

                foreach (var variant in Variants.Keys)
                {
                    data.Add(name, variant);
                }
            }

            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void FormattingKeepsInvariants(string name, string variant)
    {
        var fixture = FixtureCase.Load(name);
        var options = Variants[variant](fixture.Options);
        var token = TestContext.Current.CancellationToken;

        var result = XamlFormatter.Format(fixture.Input, options, token);
        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.True(TextEdits.IsValid(fixture.Input, result.Edits));
        var output = TextEdits.Apply(fixture.Input, result.Edits);

        var second = XamlFormatter.Format(output, options, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);

        var source = SortChildElements(fixture.Input, options, token);
        AssertLineBreaks(output, options);
        AssertExcludedRanges(source, output, options);

        var (collapsedInput, before) = Collapse(source, XamlScanner.Scan(source, token).Tokens.Span, options.CollapseEmptyElements);
        var reordered = options.SortAttributes || (options.FirstLineAttributes.Count > 0);
        if (!reordered)
        {
            Assert.Equal(RemoveWhitespace(collapsedInput), RemoveWhitespace(output));
        }

        var normalize = options.EndOfLine is not null;
        var values = options.FormatMarkupExtensions || (options.ThicknessAttributes.Count > 0);
        var after = GetTokens(output, token);
        Assert.Equal(before.Count, after.Count);
        AssertBlankLines(source, before, output, after, options);
        for (var i = 0; i < before.Count; i++)
        {
            Assert.Equal(before[i].Kind, after[i].Kind);
            Assert.Equal(before[i].IsProtected, after[i].IsProtected);
            if ((before[i].Kind == XamlTokenKind.Comment) && !before[i].IsProtected && ((options.CommentPadding is not null) || options.IndentComments))
            {
                Assert.Equal(CommentText(source, before[i].Range, options), CommentText(output, after[i].Range, options));
                if (options.IndentComments)
                {
                    AssertCommentShape(source, before[i].Range, output, after[i].Range, options);
                }

                continue;
            }

            if ((before[i].Kind is not (XamlTokenKind.StartTag or XamlTokenKind.EndTag)) || before[i].IsProtected)
            {
                Assert.Equal(Text(source, before[i].Range, normalize), Text(output, after[i].Range, normalize));
                continue;
            }

            Assert.Equal(Text(source, before[i].Name), Text(output, after[i].Name));
            if (before[i].Kind == XamlTokenKind.EndTag)
            {
                Assert.Equal(after[i].Name.End + 1, after[i].Range.End);
                continue;
            }

            Assert.Equal(before[i].IsEmptyElement, after[i].IsEmptyElement);
            Assert.All(after[i].Attributes, static x => Assert.Equal(x.Name.End + 1, x.Value.Offset));
            var expected = before[i].Attributes.Select(x => AttributeText(source, x, normalize, values));
            var actual = after[i].Attributes.Select(x => AttributeText(output, x, normalize, values));
            if (reordered)
            {
                expected = expected.Order(StringComparer.Ordinal);
                actual = actual.Order(StringComparer.Ordinal);
            }

            Assert.Equal(expected, actual);
        }
    }

    private static string SortChildElements(string source, FormatterOptions options, CancellationToken cancellationToken)
    {
        if (!ChildElementSorter.CanSort(source, options))
        {
            return source;
        }

        var layout = options with { SortGridChildren = false, SortSetters = false, VisualStatesBeforeContent = false };
        source = TextEdits.Apply(source, XamlFormatter.Format(source, layout, cancellationToken).Edits);
        var tokens = XamlScanner.Scan(source, cancellationToken).Tokens.Span;
        var sorted = ChildElementSorter.Sort(source, tokens, options, cancellationToken);
        if (sorted is null)
        {
            return source;
        }

        Assert.Equal(sorted.Text, TextEdits.Apply(source, sorted.CreateEdits(source, tokens)));
        var sortedTokens = XamlScanner.Scan(sorted.Text, cancellationToken).Tokens.Span;
        Assert.True(sorted.IsValid(tokens, sortedTokens));
        Assert.Equal(GetTexts(source, tokens), GetTexts(sorted.Text, sortedTokens));
        return sorted.Text;
    }

    private static List<string> GetTexts(string source, ReadOnlySpan<XamlToken> tokens) =>
        tokens.ToArray().Select(x => Text(source, x.Range)).Order(StringComparer.Ordinal).ToList();

    private static List<XamlToken> GetTokens(string source, CancellationToken cancellationToken) =>
        XamlScanner.Scan(source, cancellationToken).Tokens.ToArray()
            .Where(x => !IsWhitespaceText(source, x))
            .ToList();

    private static (string Text, List<XamlToken> Tokens) Collapse(string source, ReadOnlySpan<XamlToken> tokens, CollapseEmptyElements mode)
    {
        var edits = new List<TextEdit>();
        var result = new List<XamlToken>();
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            var end = GetCollapsedEnd(source, tokens, i, mode);
            if (end >= 0)
            {
                edits.Add(new TextEdit(token.Range.End - 1, tokens[end].Range.End - token.Range.End + 1, "/>"));
                result.Add(token with { IsEmptyElement = true });
                i = end;
            }
            else if (!IsWhitespaceText(source, token))
            {
                result.Add(token);
            }
        }

        return (TextEdits.Apply(source, edits), result);
    }

    private static int GetCollapsedEnd(string source, ReadOnlySpan<XamlToken> tokens, int index, CollapseEmptyElements mode)
    {
        var token = tokens[index];
        if ((mode == CollapseEmptyElements.None) || (token.Kind != XamlTokenKind.StartTag) || token.IsProtected || token.IsEmptyElement || (Text(source, token.Name).Split(':')[^1] == "String"))
        {
            return -1;
        }

        var next = index + 1;
        if ((mode == CollapseEmptyElements.Whitespace) && (next < tokens.Length) && IsWhitespaceText(source, tokens[next]))
        {
            next++;
        }

        return (next < tokens.Length) && (tokens[next].Kind == XamlTokenKind.EndTag) ? next : -1;
    }

    private static bool IsWhitespaceText(string source, XamlToken token) =>
        (token.Kind == XamlTokenKind.Text) && !token.IsProtected && String.IsNullOrWhiteSpace(Text(source, token.Range));

    private static void AssertLineBreaks(string output, FormatterOptions options)
    {
        var lineBreak = LineBreak.Get(options.EndOfLine);
        if (lineBreak is not null)
        {
            Assert.True(LineBreak.IndexOfOther(output, lineBreak, out _) < 0);
        }

        var trailing = output[output.TrimEnd().Length..];
        if (options.InsertFinalNewline == true)
        {
            string[] expected = lineBreak is null ? ["\n", "\r\n", "\r"] : [lineBreak];
            Assert.Contains(trailing, expected);
        }
        else if (options.InsertFinalNewline == false)
        {
            Assert.Empty(trailing);
        }
    }

    private static void AssertExcludedRanges(string source, string output, FormatterOptions options) =>
        Assert.Equal(GetExcludedRanges(source, options), GetExcludedRanges(output, options));

    private static IEnumerable<string> GetExcludedRanges(string source, FormatterOptions options) =>
        Regex.Matches(source, @"<!--\s*@formatter:off\b.*?-->(.*?)\s*(<!--\s*@formatter:on\b|\z)", RegexOptions.Singleline)
            .Select(x => Text(source, new TextRange(x.Groups[1].Index, x.Groups[1].Length), options.EndOfLine is not null));

    private static void AssertBlankLines(string source, List<XamlToken> before, string output, List<XamlToken> after, FormatterOptions options)
    {
        var depth = 0;
        for (var i = 1; i < before.Count; i++)
        {
            var first = (before[i - 1].Kind == XamlTokenKind.StartTag) && !before[i - 1].IsEmptyElement;
            var last = before[i].Kind == XamlTokenKind.EndTag;
            depth += first ? 1 : before[i - 1].Kind == XamlTokenKind.EndTag ? -1 : 0;

            var gap = source[before[i - 1].Range.End..before[i].Range.Offset];
            var lineBreaks = CountLineBreaks(gap);
            if ((lineBreaks == 0) || !String.IsNullOrWhiteSpace(gap))
            {
                continue;
            }

            var trimmed = (options.TrimBlankLines == TrimBlankLines.All) || ((options.TrimBlankLines == TrimBlankLines.Nested) && (depth > 1));
            var limit = (first && last) ? Int32.MaxValue : (trimmed && (first || last)) ? 1 : (options.MaxBlankLines + 1) ?? Int32.MaxValue;
            Assert.Equal(Math.Min(lineBreaks, limit), CountLineBreaks(output[after[i - 1].Range.End..after[i].Range.Offset]));
        }
    }

    private static int CountLineBreaks(string text) =>
        text.Replace("\r\n", "\n", StringComparison.Ordinal).Count(static x => x is '\r' or '\n');

    private static void AssertCommentShape(string source, TextRange before, string output, TextRange after, FormatterOptions options)
    {
        var column = GetColumn(source, before.Offset, options);
        var lines = GetCommentLines(source, before, options).Select(x => x - column).ToList();
        var outputColumn = GetColumn(output, after.Offset, options);
        if (lines.Exists(x => x + outputColumn < 0))
        {
            Assert.Equal(Text(source, before, true), Text(output, after, true));
        }
        else
        {
            Assert.Equal(lines, GetCommentLines(output, after, options).Select(x => x - outputColumn));
        }
    }

    private static int GetColumn(string source, int offset, FormatterOptions options)
    {
        var line = source.AsSpan(0, offset);
        return TagLayout.Measure(0, line[(line.LastIndexOfAny('\r', '\n') + 1)..], options.TabWidth, false);
    }

    private static IEnumerable<int> GetCommentLines(string source, TextRange range, FormatterOptions options) =>
        Text(source, range, true).Split('\n').Skip(1)
            .Where(static x => !String.IsNullOrWhiteSpace(x))
            .Select(x => TagLayout.Measure(0, x.AsSpan(0, x.Length - x.TrimStart(' ', '\t').Length), options.TabWidth, false));

    private static string Text(string source, TextRange range) => source.Substring(range.Offset, range.Length);

    private static string Text(string source, TextRange range, bool normalize) =>
        normalize ? Text(source, range).Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n') : Text(source, range);

    private static string CommentText(string source, TextRange range, FormatterOptions options)
    {
        var text = Text(source, range, options.EndOfLine is not null)[4..^3];
        if (options.CommentPadding is not null)
        {
            text = text.Trim(' ', '\t', '\r', '\n');
        }

        return options.IndentComments ? Regex.Replace(text, "(?<=[\r\n])[ \t]+", string.Empty) : text;
    }

    private static string AttributeText(string source, XamlAttributeToken attribute, bool normalize, bool values)
    {
        var value = Text(source, attribute.Value, normalize);
        return Text(source, attribute.Name) + "=" + (values ? RemoveWhitespace(value) : value);
    }

    private static string RemoveWhitespace(string source) => string.Concat(source.Where(static x => !Char.IsWhiteSpace(x)));
}

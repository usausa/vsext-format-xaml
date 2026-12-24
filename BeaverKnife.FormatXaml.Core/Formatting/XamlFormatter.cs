namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public static class XamlFormatter
{
    public const int MaxSourceLength = 16 * 1024 * 1024;

    private const string EmptyElementClose = "/>";

    private const string CommentStart = "<!--";

    private const string CommentEnd = "-->";

    private const int MaxStackAttributes = 32;

    public static FormatResult Format(string source, FormatterOptions options, CancellationToken cancellationToken)
    {
        ValidateOptions(options);
        cancellationToken.ThrowIfCancellationRequested();

        if (source.Length > MaxSourceLength)
        {
            var message = String.Format(CultureInfo.InvariantCulture, "Source length exceeds {0} characters.", MaxSourceLength);
            return Fail(FormatStatus.LimitExceeded, new Diagnostic(DiagnosticCodes.LimitExceeded, DiagnosticSeverity.Error, message, null, null, null, null));
        }

        var diagnostic = XamlValidator.Validate(source);
        if (diagnostic is not null)
        {
            return Fail(diagnostic.Code == DiagnosticCodes.UnsupportedInput ? FormatStatus.UnsupportedInput : FormatStatus.InvalidInput, diagnostic);
        }

        var scan = XamlScanner.Scan(source, cancellationToken);
        if (scan.Diagnostic is not null)
        {
            return Fail(FormatStatus.LimitExceeded, scan.Diagnostic);
        }

        var edits = CreateEdits(source, scan.Tokens.Span, options, cancellationToken);
        if ((edits is not null) && ChildElementSorter.CanSort(source, options))
        {
            edits = SortChildElements(source, scan.Tokens.Span, edits, options, cancellationToken);
        }

        if (edits is null)
        {
            return Fail(FormatStatus.InternalError, new Diagnostic(DiagnosticCodes.InternalError, DiagnosticSeverity.Error, "Generated edits are invalid.", null, null, null, null));
        }

        return new FormatResult(FormatStatus.Success, edits, []);
    }

    private static List<TextEdit>? SortChildElements(string source, ReadOnlySpan<XamlToken> tokens, List<TextEdit> edits, FormatterOptions options, CancellationToken cancellationToken)
    {
        var text = source;
        if (edits.Count > 0)
        {
            text = TextEdits.Apply(source, edits);
            tokens = XamlScanner.Scan(text, cancellationToken).Tokens.Span;
        }

        var sorted = ChildElementSorter.Sort(text, tokens, options, cancellationToken);
        if (sorted is null)
        {
            return edits;
        }

        var scan = XamlScanner.Scan(sorted.Text, cancellationToken);
        var sortedEdits = sorted.IsValid(tokens, scan.Tokens.Span) ? CreateEdits(sorted.Text, scan.Tokens.Span, options, cancellationToken) : null;
        if (sortedEdits is null)
        {
            return null;
        }

        var result = TextEdits.Compose(edits, text, TextEdits.Compose(sorted.CreateEdits(text, tokens), sorted.Text, sortedEdits));
        result.RemoveAll(x => source.AsSpan(x.Offset, x.Length).SequenceEqual(x.Replacement));
        return TextEdits.IsValid(source, result) && (TextEdits.Apply(source, result) == TextEdits.Apply(sorted.Text, sortedEdits)) ? result : null;
    }

    private static List<TextEdit>? CreateEdits(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, CancellationToken cancellationToken)
    {
        var lineBreak = LineBreak.Select(source, options.EndOfLine, out var mixed);
        var edits = CreateEdits(source, tokens, options, lineBreak, cancellationToken);
        if (mixed && (edits is not null))
        {
            var outputLineBreak = LineBreak.Detect(TextEdits.Apply(source, edits), out _);
            if (outputLineBreak != lineBreak)
            {
                edits = CreateEdits(source, tokens, options, outputLineBreak, cancellationToken);
            }
        }

        return edits;
    }

    private static List<TextEdit>? CreateEdits(string source, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, string lineBreak, CancellationToken cancellationToken)
    {
        var edits = TagLayout.CreateEdits(source, tokens, options, lineBreak, cancellationToken);
        if (options.InsertFinalNewline is { } insertFinalNewline)
        {
            LineBreak.AddFinalEdit(source, tokens, insertFinalNewline, options.EndOfLine is null, lineBreak, edits);
        }

        var converted = options.EndOfLine is not null ? LineBreak.Convert(source, edits, lineBreak, cancellationToken) : null;
        edits = converted ?? edits;
        return IsSafe(source, CollectionsMarshal.AsSpan(edits), tokens, options, converted is not null, cancellationToken) ? edits : null;
    }

    private static void ValidateOptions(FormatterOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxAttributesOnOneLine, nameof(options));
        if (options.MaxAttributesPerLine is { } perLine)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(perLine, nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.IndentSize, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.IndentSize, FormatterOptions.MaxSpaceCount, nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.TabWidth, nameof(options));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(options.TabWidth, FormatterOptions.MaxSpaceCount, nameof(options));
        if (options.MaxLineLength is { } maxLineLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLineLength, nameof(options));
        }

        if (options.MaxBlankLines is { } maxBlankLines)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(maxBlankLines, nameof(options));
        }

        if (options.CommentPadding is { } commentPadding)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(commentPadding, nameof(options));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(commentPadding, FormatterOptions.MaxSpaceCount, nameof(options));
        }

        if (!IsValidElementNames(options.NoWrapElements))
        {
            throw new ArgumentException("Invalid element name in NoWrapElements.", nameof(options));
        }

        if (!IsValidElementNames(options.InlineElements))
        {
            throw new ArgumentException("Invalid element name in InlineElements.", nameof(options));
        }

        if (options.SortAttributes && (options.AttributeGroups.Count == 0))
        {
            throw new ArgumentException("AttributeGroups is required when SortAttributes is enabled.", nameof(options));
        }

        if (options.SortSetters && (options.AttributeGroups.Count == 0))
        {
            throw new ArgumentException("AttributeGroups is required when SortSetters is enabled.", nameof(options));
        }

        if (options.WrapLongElements && (options.MaxLineLength is null))
        {
            throw new ArgumentException("MaxLineLength is required when WrapLongElements is enabled.", nameof(options));
        }

        if (!IsValidPatterns(options.FirstLineAttributes))
        {
            throw new ArgumentException("Invalid pattern in FirstLineAttributes.", nameof(options));
        }

        if ((options.WrapMarkupExtensions != MarkupExtensionWrap.None) && !options.FormatMarkupExtensions)
        {
            throw new ArgumentException("FormatMarkupExtensions is required when WrapMarkupExtensions is enabled.", nameof(options));
        }

        if ((options.WrapMarkupExtensions == MarkupExtensionWrap.LongLines) && (options.MaxLineLength is null))
        {
            throw new ArgumentException("MaxLineLength is required when WrapMarkupExtensions is LongLines.", nameof(options));
        }

        if (!IsValidElementNames(options.NoWrapMarkupExtensions))
        {
            throw new ArgumentException("Invalid name in NoWrapMarkupExtensions.", nameof(options));
        }

        if (!IsValidPatterns(options.ThicknessAttributes))
        {
            throw new ArgumentException("Invalid pattern in ThicknessAttributes.", nameof(options));
        }

        AttributeGroupMatcher.Create(options.AttributeGroups);
    }

    private static bool IsValidElementNames(IReadOnlyList<string> names) =>
        (names.Count <= XamlNames.MaxElementNames) && names.All(XamlNames.IsValidElementName);

    private static bool IsValidPatterns(IReadOnlyList<string> patterns) =>
        (patterns.Count <= AttributeGroupMatcher.MaxGroups) && patterns.All(AttributeGroupMatcher.IsSinglePattern);

    internal static bool IsSafe(string source, ReadOnlySpan<TextEdit> edits, ReadOnlySpan<XamlToken> tokens, FormatterOptions options, bool lineBreaksConverted, CancellationToken cancellationToken)
    {
        if (!TextEdits.IsValid(source, edits))
        {
            return false;
        }

        var lineBreak = LineBreak.Get(options.EndOfLine);
        var formatter = AttributeValueFormatter.Create(options);
        Dictionary<int, int>? regions = null;
        Dictionary<int, int>? collapses = null;
        var valueToken = 0;
        var rescan = lineBreaksConverted;
        string? checkedReplacement = null;
        foreach (ref readonly var edit in edits)
        {
            if ((lineBreak is not null) && !ReferenceEquals(edit.Replacement, checkedReplacement))
            {
                if (LineBreak.IndexOfOther(edit.Replacement, lineBreak, out _) >= 0)
                {
                    return false;
                }

                checkedReplacement = edit.Replacement;
            }

            if (IsWhitespace(source.AsSpan(edit.Offset, edit.Length)) && IsWhitespace(edit.Replacement))
            {
                if ((edit.Replacement.Length == 0) && IsAfterHyphenBeforeCommentEnd(source, edit.Offset, edit.Offset + edit.Length))
                {
                    return false;
                }

                continue;
            }

            regions ??= GetAttributeRegions(tokens);
            collapses ??= GetCollapseRegions(source, tokens);
            var editEnd = edit.Offset + edit.Length;
            if (collapses.TryGetValue(editEnd, out var closeOffset))
            {
                if ((edit.Offset <= closeOffset) &&
                    IsWhitespace(source.AsSpan(edit.Offset, closeOffset - edit.Offset)) &&
                    edit.Replacement.EndsWith(EmptyElementClose, StringComparison.Ordinal) &&
                    IsWhitespace(edit.Replacement.AsSpan(0, edit.Replacement.Length - EmptyElementClose.Length)))
                {
                    continue;
                }

                if (regions.TryGetValue(edit.Offset, out var attributesEnd) &&
                    (attributesEnd == closeOffset) &&
                    edit.Replacement.EndsWith(EmptyElementClose, StringComparison.Ordinal))
                {
                    rescan = true;
                    continue;
                }

                return false;
            }

            if (regions.TryGetValue(edit.Offset, out var end) && (end == editEnd))
            {
                rescan = true;
                continue;
            }

            if ((formatter is null) || !IsValueEdit(source, tokens, formatter, edit, ref valueToken))
            {
                return false;
            }
        }

        return !rescan || IsEquivalent(source, TextEdits.Apply(source, edits), tokens, new Comparison(lineBreaksConverted, options.CommentPadding is not null, options.IndentComments, formatter), cancellationToken);
    }

    private static bool IsAfterHyphenBeforeCommentEnd(string source, int offset, int end) =>
        (offset > 0) && (source[offset - 1] == '-') && source.AsSpan(end).StartsWith(CommentEnd, StringComparison.Ordinal);

    private static Dictionary<int, int> GetAttributeRegions(ReadOnlySpan<XamlToken> tokens)
    {
        var regions = new Dictionary<int, int>();
        foreach (ref readonly var token in tokens)
        {
            if ((token.Kind == XamlTokenKind.StartTag) && !token.IsProtected && (token.Attributes.Length > 1))
            {
                regions[token.Name.End] = token.Range.End - (token.IsEmptyElement ? 2 : 1);
            }
        }

        return regions;
    }

    private static bool IsValueEdit(string source, ReadOnlySpan<XamlToken> tokens, AttributeValueFormatter formatter, in TextEdit edit, ref int index)
    {
        while ((index < tokens.Length) && (tokens[index].Range.End <= edit.Offset))
        {
            index++;
        }

        if ((index == tokens.Length) || (tokens[index].Kind != XamlTokenKind.StartTag) || tokens[index].IsProtected)
        {
            return false;
        }

        ref readonly var token = ref tokens[index];
        foreach (ref readonly var attribute in token.Attributes.AsSpan())
        {
            if (attribute.Value.Offset + 1 == edit.Offset)
            {
                return (attribute.Value.End - 1 == edit.Offset + edit.Length) &&
                    (formatter.GetKind(source, token, attribute) != AttributeValueKind.None) &&
                    formatter.IsEquivalent(source, token, attribute, edit.Replacement);
            }
        }

        return false;
    }

    private static Dictionary<int, int> GetCollapseRegions(string source, ReadOnlySpan<XamlToken> tokens)
    {
        var regions = new Dictionary<int, int>();
        for (var i = 0; i < tokens.Length; i++)
        {
            ref readonly var token = ref tokens[i];
            if ((token.Kind != XamlTokenKind.StartTag) || token.IsProtected || token.IsEmptyElement)
            {
                continue;
            }

            var next = SkipWhitespaceText(source, tokens, i + 1);
            if ((next < tokens.Length) && (tokens[next].Kind == XamlTokenKind.EndTag))
            {
                regions[tokens[next].Range.End] = token.Range.End - 1;
            }
        }

        return regions;
    }

    private static bool IsEquivalent(string source, string output, ReadOnlySpan<XamlToken> tokens, Comparison comparison, CancellationToken cancellationToken)
    {
        var scan = XamlScanner.Scan(output, cancellationToken);
        if (scan.Diagnostic is not null)
        {
            return false;
        }

        var outputTokens = scan.Tokens.Span;
        var i = 0;
        var j = 0;
        while (true)
        {
            i = SkipWhitespaceText(source, tokens, i);
            j = SkipWhitespaceText(output, outputTokens, j);
            if ((i == tokens.Length) || (j == outputTokens.Length))
            {
                return (i == tokens.Length) && (j == outputTokens.Length);
            }

            ref readonly var before = ref tokens[i++];
            ref readonly var after = ref outputTokens[j++];
            if ((before.Kind != after.Kind) || (before.IsProtected != after.IsProtected))
            {
                return false;
            }

            if (before.Kind != XamlTokenKind.StartTag)
            {
                var beforeText = GetText(source, before.Range);
                var afterText = GetText(output, after.Range);
                var isComment = (before.Kind == XamlTokenKind.Comment) && !before.IsProtected;
                if ((before.Kind == XamlTokenKind.EndTag) && !before.IsProtected)
                {
                    beforeText = GetText(source, before.Name);
                    afterText = GetText(output, after.Name);
                }
                else if (comparison.IgnoreCommentPadding && isComment)
                {
                    beforeText = GetCommentBody(beforeText);
                    afterText = GetCommentBody(afterText);
                }

                if (!AreEqual(beforeText, afterText, comparison.IgnoreLineBreaks, comparison.IgnoreCommentIndent && isComment))
                {
                    return false;
                }

                continue;
            }

            var collapsed = !before.IsEmptyElement && after.IsEmptyElement;
            if (((before.IsEmptyElement != after.IsEmptyElement) && !collapsed) ||
                !source.AsSpan(before.Range.Offset, before.Name.End - before.Range.Offset).SequenceEqual(output.AsSpan(after.Range.Offset, after.Name.End - after.Range.Offset)) ||
                !AreAttributesEquivalent(source, before, output, after, comparison))
            {
                return false;
            }

            if (collapsed)
            {
                i = SkipWhitespaceText(source, tokens, i);
                if ((i == tokens.Length) || (tokens[i].Kind != XamlTokenKind.EndTag))
                {
                    return false;
                }

                i++;
            }
        }
    }

    private static int SkipWhitespaceText(string text, ReadOnlySpan<XamlToken> tokens, int index)
    {
        while ((index < tokens.Length) &&
               (tokens[index].Kind == XamlTokenKind.Text) &&
               !tokens[index].IsProtected &&
               IsWhitespace(GetText(text, tokens[index].Range)))
        {
            index++;
        }

        return index;
    }

    [SkipLocalsInit]
    private static bool AreAttributesEquivalent(string source, in XamlToken beforeToken, string output, in XamlToken afterToken, Comparison comparison)
    {
        var before = beforeToken.Attributes.AsSpan();
        var after = afterToken.Attributes.AsSpan();
        var count = before.Length;
        if (count != after.Length)
        {
            return false;
        }

        var same = true;
        for (var i = 0; same && (i < count); i++)
        {
            same = AreAttributesEqual(source, beforeToken, before[i], output, after[i], comparison);
        }

        if (same)
        {
            return true;
        }

        var left = count <= MaxStackAttributes ? stackalloc int[MaxStackAttributes] : new int[count];
        var right = count <= MaxStackAttributes ? stackalloc int[MaxStackAttributes] : new int[count];
        SortByName(source, before, left[..count]);
        SortByName(output, after, right[..count]);
        for (var i = 0; i < count; i++)
        {
            if (!AreAttributesEqual(source, beforeToken, before[left[i]], output, after[right[i]], comparison))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreAttributesEqual(string source, in XamlToken token, in XamlAttributeToken before, string output, in XamlAttributeToken after, Comparison comparison)
    {
        if (AreEqual(GetText(source, before.Range), GetText(output, after.Range), comparison.IgnoreLineBreaks))
        {
            return true;
        }

        if (token.IsProtected || !GetText(source, before.Name).SequenceEqual(GetText(output, after.Name)))
        {
            return false;
        }

        return AreEqual(GetText(source, before.Value), GetText(output, after.Value), comparison.IgnoreLineBreaks) ||
               ((comparison.Values is { } values) &&
                (source[before.Value.Offset] == output[after.Value.Offset]) &&
                values.IsEquivalent(source, token, before, output.AsSpan(after.Value.Offset + 1, after.Value.Length - 2)));
    }

    private static bool AreEqual(ReadOnlySpan<char> x, ReadOnlySpan<char> y, bool ignoreLineBreaks, bool ignoreIndent = false)
    {
        if (x.SequenceEqual(y))
        {
            return true;
        }

        if (!ignoreLineBreaks && !ignoreIndent)
        {
            return false;
        }

        while (true)
        {
            var i = x.IndexOfAny('\r', '\n');
            var j = y.IndexOfAny('\r', '\n');
            if ((i < 0) || (j < 0) || (i != j) || !x[..i].SequenceEqual(y[..j]))
            {
                return (i < 0) && (j < 0) && x.SequenceEqual(y);
            }

            var xLength = GetLineBreakLength(x, i);
            var yLength = GetLineBreakLength(y, j);
            if (!ignoreLineBreaks && !x.Slice(i, xLength).SequenceEqual(y.Slice(j, yLength)))
            {
                return false;
            }

            x = x[(i + xLength)..];
            y = y[(j + yLength)..];
            if (ignoreIndent)
            {
                x = x.TrimStart(" \t");
                y = y.TrimStart(" \t");
            }
        }
    }

    private static int GetLineBreakLength(ReadOnlySpan<char> text, int index) =>
        (text[index] == '\r') && (index + 1 < text.Length) && (text[index + 1] == '\n') ? 2 : 1;

    private static ReadOnlySpan<char> GetCommentBody(ReadOnlySpan<char> comment) =>
        comment[CommentStart.Length..^CommentEnd.Length].Trim(" \t");

    private static void SortByName(string text, ReadOnlySpan<XamlAttributeToken> attributes, Span<int> order)
    {
        for (var i = 0; i < order.Length; i++)
        {
            var name = GetText(text, attributes[i].Name);
            var j = i;
            while ((j > 0) && (GetText(text, attributes[order[j - 1]].Name).SequenceCompareTo(name) > 0))
            {
                order[j] = order[j - 1];
                j--;
            }

            order[j] = i;
        }
    }

    private static ReadOnlySpan<char> GetText(string text, TextRange range) => text.AsSpan(range.Offset, range.Length);

    private static bool IsWhitespace(ReadOnlySpan<char> text) => XmlWhitespace.IsWhitespace(text);

    private static FormatResult Fail(FormatStatus status, Diagnostic diagnostic) => new(status, [], [diagnostic]);

    private readonly record struct Comparison(bool IgnoreLineBreaks, bool IgnoreCommentPadding, bool IgnoreCommentIndent, AttributeValueFormatter? Values);
}

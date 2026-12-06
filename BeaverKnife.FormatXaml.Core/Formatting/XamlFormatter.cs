namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public static class XamlFormatter
{
    public const int MaxSourceLength = 16 * 1024 * 1024;

    private const string DialectRequiredMessage =
        "Undeclared namespace prefix. Set \"dialect\": \"maui11\" in .format-xaml.json or '--dialect maui11' for MAUI 11 implicit namespaces.";

    public static FormatResult Format(string source, FormatterOptions options, CancellationToken cancellationToken)
    {
        ValidateOptions(options);
        cancellationToken.ThrowIfCancellationRequested();

        if (source.Length > MaxSourceLength)
        {
            var message = String.Format(CultureInfo.InvariantCulture, "Source length exceeds {0} characters.", MaxSourceLength);
            return Fail(FormatStatus.LimitExceeded, new Diagnostic(DiagnosticCodes.LimitExceeded, DiagnosticSeverity.Error, message, null, null, null, null));
        }

        var diagnostic = Validate(source, options.Dialect);
        if (diagnostic is not null)
        {
            return Fail(diagnostic.Code == DiagnosticCodes.UnsupportedInput ? FormatStatus.UnsupportedInput : FormatStatus.InvalidInput, diagnostic);
        }

        var scan = XamlScanner.Scan(source, options.Dialect, cancellationToken);
        if (scan.Diagnostic is not null)
        {
            return Fail(FormatStatus.LimitExceeded, scan.Diagnostic);
        }

        var edits = TagLayout.CreateEdits(source, scan.Tokens, options, cancellationToken);
        if (!IsSafe(source, edits, scan.Tokens, options.Dialect, cancellationToken))
        {
            return Fail(FormatStatus.InternalError, new Diagnostic(DiagnosticCodes.InternalError, DiagnosticSeverity.Error, "Generated edits are invalid.", null, null, null, null));
        }

        return new FormatResult(FormatStatus.Success, edits, []);
    }

    private static void ValidateOptions(FormatterOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxAttributesOnOneLine, nameof(options));
        if (options.MaxAttributesPerLine is { } perLine)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(perLine, nameof(options));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.IndentSize, nameof(options));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.TabWidth, nameof(options));
        if (options.MaxLineLength is { } maxLineLength)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLineLength, nameof(options));
        }

        if ((options.NoWrapElements.Count > XamlNames.MaxElementNames) || !options.NoWrapElements.All(XamlNames.IsValidElementName))
        {
            throw new ArgumentException("Invalid element name in NoWrapElements.", nameof(options));
        }

        if (options.SeparateAttributeGroups && (options.AttributeGroups.Count == 0))
        {
            throw new ArgumentException("AttributeGroups is required when SeparateAttributeGroups is enabled.", nameof(options));
        }

        if (options.SortAttributes && (options.AttributeGroups.Count == 0))
        {
            throw new ArgumentException("AttributeGroups is required when SortAttributes is enabled.", nameof(options));
        }

        AttributeGroupMatcher.Create(options.AttributeGroups);
    }

    internal static bool IsSafe(string source, IReadOnlyList<TextEdit> edits, IReadOnlyList<XamlToken> tokens, XamlDialect dialect, CancellationToken cancellationToken)
    {
        if (!TextEdits.IsValid(source, edits))
        {
            return false;
        }

        Dictionary<int, int>? regions = null;
        foreach (var edit in edits)
        {
            if (IsWhitespace(source.AsSpan(edit.Offset, edit.Length)) && IsWhitespace(edit.Replacement))
            {
                continue;
            }

            regions ??= GetAttributeRegions(tokens);
            if (!regions.TryGetValue(edit.Offset, out var end) || (end != edit.Offset + edit.Length))
            {
                return false;
            }
        }

        return (regions is null) || IsEquivalent(source, TextEdits.Apply(source, edits), tokens, dialect, cancellationToken);
    }

    private static Dictionary<int, int> GetAttributeRegions(IEnumerable<XamlToken> tokens)
    {
        var regions = new Dictionary<int, int>();
        foreach (var token in tokens)
        {
            if ((token.Kind == XamlTokenKind.StartTag) && !token.IsProtected && (token.Attributes.Count > 1))
            {
                regions[token.Name.End] = token.Range.End - (token.IsEmptyElement ? 2 : 1);
            }
        }

        return regions;
    }

    private static bool IsEquivalent(string source, string output, IReadOnlyList<XamlToken> tokens, XamlDialect dialect, CancellationToken cancellationToken)
    {
        var scan = XamlScanner.Scan(output, dialect, cancellationToken);
        if ((scan.Diagnostic is not null) || (scan.Tokens.Count != tokens.Count))
        {
            return false;
        }

        for (var i = 0; i < tokens.Count; i++)
        {
            var before = tokens[i];
            var after = scan.Tokens[i];
            if (before.Kind != after.Kind)
            {
                return false;
            }

            if (before.Kind != XamlTokenKind.StartTag)
            {
                if (!GetText(source, before.Range).SequenceEqual(GetText(output, after.Range)))
                {
                    return false;
                }

                continue;
            }

            if ((before.IsEmptyElement != after.IsEmptyElement) ||
                !source.AsSpan(before.Range.Offset, before.Name.End - before.Range.Offset).SequenceEqual(output.AsSpan(after.Range.Offset, after.Name.End - after.Range.Offset)) ||
                !AreAttributesEquivalent(source, before, output, after))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreAttributesEquivalent(string source, XamlToken before, string output, XamlToken after)
    {
        if (before.Attributes.Count != after.Attributes.Count)
        {
            return false;
        }

        var same = true;
        for (var i = 0; same && (i < before.Attributes.Count); i++)
        {
            same = GetText(source, before.Attributes[i].Range).SequenceEqual(GetText(output, after.Attributes[i].Range));
        }

        return same || GetAttributeTexts(source, before).SequenceEqual(GetAttributeTexts(output, after), StringComparer.Ordinal);
    }

    private static List<string> GetAttributeTexts(string text, XamlToken token)
    {
        var list = new List<string>(token.Attributes.Count);
        foreach (var attribute in token.Attributes)
        {
            list.Add(GetText(text, attribute.Range).ToString());
        }

        list.Sort(StringComparer.Ordinal);
        return list;
    }

    private static ReadOnlySpan<char> GetText(string text, TextRange range) => text.AsSpan(range.Offset, range.Length);

    private static bool IsWhitespace(ReadOnlySpan<char> text)
    {
        foreach (var c in text)
        {
            if (c is not (' ' or '\t' or '\r' or '\n'))
            {
                return false;
            }
        }

        return true;
    }

    private static Diagnostic? Validate(string source, XamlDialect dialect)
    {
        var diagnostic = XamlValidator.Validate(source, dialect);
        if ((diagnostic is not null) &&
            (dialect == XamlDialect.Auto) &&
            (diagnostic.Code == DiagnosticCodes.InvalidStructure) &&
            (XamlValidator.Validate(source, XamlDialect.Maui11) is null))
        {
            return diagnostic with { Code = DiagnosticCodes.DialectRequired, Message = DialectRequiredMessage };
        }

        return diagnostic;
    }

    private static FormatResult Fail(FormatStatus status, Diagnostic diagnostic) => new(status, [], [diagnostic]);
}

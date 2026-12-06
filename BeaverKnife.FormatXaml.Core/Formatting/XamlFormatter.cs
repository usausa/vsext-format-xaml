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
        if (!IsSafe(source, edits))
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

        AttributeGroupMatcher.Create(options.AttributeGroups);
    }

    private static bool IsSafe(string source, List<TextEdit> edits)
    {
        if (!TextEdits.IsValid(source, edits))
        {
            return false;
        }

        foreach (var edit in edits)
        {
            if (!IsWhitespace(source.AsSpan(edit.Offset, edit.Length)) || !IsWhitespace(edit.Replacement))
            {
                return false;
            }
        }

        return true;
    }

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

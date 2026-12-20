namespace BeaverKnife.FormatXaml.Tools.Files;

using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

internal sealed partial class SourceDocument
{
    private const string Utf8Name = "utf-8";

    private const string Utf16Name = "utf-16";

    private const string Utf16LeName = "utf-16le";

    private const string Utf16BeName = "utf-16be";

    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static readonly UnicodeEncoding Utf16Le = new(false, true, true);

    private static readonly UnicodeEncoding Utf16Be = new(true, true, true);

    private SourceDocument(byte[] bytes, string text, FileEncoding encoding)
    {
        Bytes = bytes;
        Text = text;
        Encoding = encoding;
    }

    public ReadOnlyMemory<byte> Bytes { get; }

    public string Text { get; }

    public FileEncoding Encoding { get; }

    public string TextHash => CreateTextHash(Text);

    public static string CreateTextHash(string text)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(System.Text.Encoding.UTF8.GetByteCount(text));
        try
        {
            var length = System.Text.Encoding.UTF8.GetBytes(text, buffer);
            Span<byte> digest = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(buffer.AsSpan(0, length), digest);
            return "sha256:" + Convert.ToHexStringLower(digest);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public static SourceDocument Decode(byte[] bytes, out Diagnostic? diagnostic)
    {
        diagnostic = null;
        if (DetectEncoding(bytes) is not { } encoding)
        {
            diagnostic = CreateEncodingDiagnostic("Unsupported encoding. Use UTF-8 or UTF-16 with BOM.");
            return new SourceDocument(bytes, string.Empty, FileEncoding.Utf8);
        }

        var decoder = GetEncoding(encoding);
        var preambleLength = GetPreamble(encoding).Length;
        string text;
        try
        {
            text = decoder.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        }
        catch (DecoderFallbackException)
        {
            diagnostic = CreateEncodingDiagnostic("The file cannot be decoded as " + decoder.WebName + ".");
            return new SourceDocument(bytes, string.Empty, encoding);
        }

        var declared = DeclarationRegex().Match(text);
        if (declared.Success && !IsCompatible(declared.Groups["encoding"].Value, encoding))
        {
            diagnostic = CreateEncodingDiagnostic("The XML declaration encoding '" + declared.Groups["encoding"].Value + "' does not match the file encoding.");
        }

        return new SourceDocument(bytes, text, encoding);
    }

    public static byte[] Encode(string text, FileEncoding encoding)
    {
        var target = GetEncoding(encoding);
        var preamble = GetPreamble(encoding);
        var result = new byte[preamble.Length + target.GetByteCount(text)];
        preamble.CopyTo(result);
        target.GetBytes(text, result.AsSpan(preamble.Length));
        return result;
    }

    public static bool IsEncoded(byte[] content, string text, FileEncoding encoding)
    {
        var document = Decode(content, out var diagnostic);
        return (diagnostic is null) && (document.Encoding == encoding) && (document.Text == text);
    }

    public TextEdit? CreateDeclarationEdit(FileEncoding encoding)
    {
        var declared = DeclarationRegex().Match(Text);
        if (!declared.Success)
        {
            return null;
        }

        var value = declared.Groups["encoding"];
        if (IsDeclared(value.Value, encoding))
        {
            return null;
        }

        return new TextEdit(value.Index, value.Length, IsUtf16(encoding) ? Utf16Name : Utf8Name);
    }

    [GeneratedRegex("""\A<\?xml\s[^?]*?encoding\s*=\s*["'](?<encoding>[^"']*)["']""", RegexOptions.CultureInvariant)]
    private static partial Regex DeclarationRegex();

    private static FileEncoding? DetectEncoding(byte[] bytes)
    {
        if (bytes is [0x00, 0x00, 0xFE, 0xFF, ..] or [0xFF, 0xFE, 0x00, 0x00, ..])
        {
            return null;
        }

        return bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => FileEncoding.Utf8Bom,
            [0xFF, 0xFE, ..] => FileEncoding.Utf16Le,
            [0xFE, 0xFF, ..] => FileEncoding.Utf16Be,
            _ => FileEncoding.Utf8
        };
    }

    private static Encoding GetEncoding(FileEncoding encoding) => encoding switch
    {
        FileEncoding.Utf16Le => Utf16Le,
        FileEncoding.Utf16Be => Utf16Be,
        _ => Utf8
    };

    private static ReadOnlySpan<byte> GetPreamble(FileEncoding encoding) => encoding switch
    {
        FileEncoding.Utf8Bom => [0xEF, 0xBB, 0xBF],
        FileEncoding.Utf16Le => [0xFF, 0xFE],
        FileEncoding.Utf16Be => [0xFE, 0xFF],
        _ => []
    };

    private static bool IsUtf16(FileEncoding encoding) => encoding is FileEncoding.Utf16Le or FileEncoding.Utf16Be;

    private static bool IsCompatible(string declared, FileEncoding encoding)
    {
        return IsUtf16(encoding)
            ? Is(declared, Utf16Name) || Is(declared, Utf16LeName) || Is(declared, Utf16BeName)
            : Is(declared, Utf8Name);
    }

    private static bool IsDeclared(string declared, FileEncoding encoding) => encoding switch
    {
        FileEncoding.Utf16Le => Is(declared, Utf16Name) || Is(declared, Utf16LeName),
        FileEncoding.Utf16Be => Is(declared, Utf16Name) || Is(declared, Utf16BeName),
        _ => Is(declared, Utf8Name)
    };

    private static bool Is(string declared, string name) => declared.Equals(name, StringComparison.OrdinalIgnoreCase);

    private static Diagnostic CreateEncodingDiagnostic(string message) =>
        new(DiagnosticCodes.UnsupportedEncoding, DiagnosticSeverity.Error, message, null, null, null, null);
}

namespace BeaverKnife.FormatXaml.Tools.Files;

using System.Buffers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal sealed partial class SourceDocument
{
    private static readonly UTF8Encoding Utf8 = new(false, true);

    private static readonly UnicodeEncoding Utf16Le = new(false, true, true);

    private static readonly UnicodeEncoding Utf16Be = new(true, true, true);

    private SourceDocument(byte[] bytes, string text, Encoding encoding, int preambleLength)
    {
        Bytes = bytes;
        Text = text;
        Encoding = encoding;
        PreambleLength = preambleLength;
    }

    public ReadOnlyMemory<byte> Bytes { get; }

    public string Text { get; }

    public Encoding Encoding { get; }

    public bool HasUtf8Bom => (PreambleLength > 0) && Encoding.CodePage == Utf8.CodePage;

    public int PreambleLength { get; }

    public string TextHash => CreateTextHash(Text);

    public static string CreateTextHash(string text)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(Encoding.UTF8.GetByteCount(text));
        try
        {
            var length = Encoding.UTF8.GetBytes(text, buffer);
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
        var (encoding, preambleLength, isUnicode) = DetectEncoding(bytes);
        if (encoding is null)
        {
            diagnostic = CreateEncodingDiagnostic("Unsupported encoding. Use UTF-8 or UTF-16 with BOM.");
            return new SourceDocument(bytes, string.Empty, Utf8, 0);
        }

        string text;
        try
        {
            text = encoding.GetString(bytes, preambleLength, bytes.Length - preambleLength);
        }
        catch (DecoderFallbackException)
        {
            diagnostic = CreateEncodingDiagnostic("The file cannot be decoded as " + encoding.WebName + ".");
            return new SourceDocument(bytes, string.Empty, encoding, preambleLength);
        }

        var declared = DeclarationRegex().Match(text);
        if (declared.Success && !IsCompatible(declared.Groups["encoding"].Value, isUnicode))
        {
            diagnostic = CreateEncodingDiagnostic("The XML declaration encoding '" + declared.Groups["encoding"].Value + "' does not match the file encoding.");
        }

        return new SourceDocument(bytes, text, encoding, preambleLength);
    }

    public byte[] Encode(string text)
    {
        var result = new byte[PreambleLength + Encoding.GetByteCount(text)];
        Bytes.Span[..PreambleLength].CopyTo(result);
        Encoding.GetBytes(text, result.AsSpan(PreambleLength));
        return result;
    }

    [GeneratedRegex("""\A<\?xml\s[^?]*?encoding\s*=\s*["'](?<encoding>[^"']*)["']""", RegexOptions.CultureInvariant)]
    private static partial Regex DeclarationRegex();

    private static (Encoding? Encoding, int PreambleLength, bool IsUnicode) DetectEncoding(byte[] bytes)
    {
        if (bytes is [0x00, 0x00, 0xFE, 0xFF, ..] or [0xFF, 0xFE, 0x00, 0x00, ..])
        {
            return (null, 0, false);
        }

        return bytes switch
        {
            [0xEF, 0xBB, 0xBF, ..] => (Utf8, 3, false),
            [0xFF, 0xFE, ..] => (Utf16Le, 2, true),
            [0xFE, 0xFF, ..] => (Utf16Be, 2, true),
            _ => (Utf8, 0, false)
        };
    }

    private static bool IsCompatible(string declared, bool isUnicode)
    {
        return isUnicode
            ? declared.Equals("utf-16", StringComparison.OrdinalIgnoreCase) ||
              declared.Equals("utf-16le", StringComparison.OrdinalIgnoreCase) ||
              declared.Equals("utf-16be", StringComparison.OrdinalIgnoreCase)
            : declared.Equals("utf-8", StringComparison.OrdinalIgnoreCase);
    }

    private static Diagnostic CreateEncodingDiagnostic(string message) =>
        new(DiagnosticCodes.UnsupportedEncoding, DiagnosticSeverity.Error, message, null, null, null, null);
}

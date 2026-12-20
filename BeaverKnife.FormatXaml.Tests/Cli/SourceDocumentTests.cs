namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Security.Cryptography;
using System.Text;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Tools.Files;

public sealed class SourceDocumentTests
{
    private const string Text = "<Grid Tag=\"あ\" />";

    public static TheoryData<byte[]> RoundTripBytes { get; } = new()
    {
        Encoding.UTF8.GetBytes(Text),
        Concat([0xEF, 0xBB, 0xBF], Encoding.UTF8.GetBytes(Text)),
        Concat([0xFF, 0xFE], Encoding.Unicode.GetBytes(Text)),
        Concat([0xFE, 0xFF], Encoding.BigEndianUnicode.GetBytes(Text))
    };

    public static TheoryData<byte[]> InvalidBytes { get; } = new()
    {
        Concat([0x3C, 0xFF, 0x3E], []),
        Concat([0xFF, 0xFE, 0x00, 0x00, 0x3C, 0x00, 0x00, 0x00], []),
        Concat([0x00, 0x00, 0xFE, 0xFF, 0x00, 0x00, 0x00, 0x3C], []),
        "<?xml version=\"1.0\" encoding=\"shift_jis\"?><Grid />"u8.ToArray(),
        Concat([0xFF, 0xFE], Encoding.Unicode.GetBytes("<?xml version=\"1.0\" encoding=\"utf-8\"?><Grid />"))
    };

    [Theory]
    [MemberData(nameof(RoundTripBytes))]
    public void EncodingIsPreserved(byte[] bytes)
    {
        var document = SourceDocument.Decode(bytes, out var diagnostic);

        Assert.Null(diagnostic);
        Assert.Equal(Text, document.Text);
        Assert.Equal(bytes, SourceDocument.Encode(Text, document.Encoding));
    }

    [Theory]
    [InlineData(FileEncoding.Utf8)]
    [InlineData(FileEncoding.Utf8Bom)]
    [InlineData(FileEncoding.Utf16Le)]
    [InlineData(FileEncoding.Utf16Be)]
    public void EncodedBytesAreReadBack(FileEncoding encoding)
    {
        var bytes = SourceDocument.Encode(Text, encoding);
        var document = SourceDocument.Decode(bytes, out var diagnostic);

        Assert.Null(diagnostic);
        Assert.Equal(encoding, document.Encoding);
        Assert.Equal(Text, document.Text);
        Assert.True(SourceDocument.IsEncoded(bytes, Text, encoding));
        Assert.False(SourceDocument.IsEncoded(bytes, Text + " ", encoding));
    }

    [Theory]
    [InlineData(FileEncoding.Utf8, "<Grid />", FileEncoding.Utf16Le, "<Grid />")]
    [InlineData(FileEncoding.Utf8, "<?xml version=\"1.0\"?><Grid />", FileEncoding.Utf16Le, "<?xml version=\"1.0\"?><Grid />")]
    [InlineData(FileEncoding.Utf8, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Grid />", FileEncoding.Utf8Bom, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Grid />")]
    [InlineData(FileEncoding.Utf8, "<?xml version=\"1.0\" encoding=\"UTF-8\"?><Grid />", FileEncoding.Utf16Le, "<?xml version=\"1.0\" encoding=\"utf-16\"?><Grid />")]
    [InlineData(FileEncoding.Utf16Le, "<?xml version='1.0' encoding='utf-16le'?><Grid />", FileEncoding.Utf16Be, "<?xml version='1.0' encoding='utf-16'?><Grid />")]
    [InlineData(FileEncoding.Utf16Le, "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Grid />", FileEncoding.Utf16Be, "<?xml version=\"1.0\" encoding=\"UTF-16\"?><Grid />")]
    [InlineData(FileEncoding.Utf16Be, "<?xml version=\"1.0\" encoding=\"utf-16\"?><Grid />", FileEncoding.Utf8, "<?xml version=\"1.0\" encoding=\"utf-8\"?><Grid />")]
    public void DeclarationFollowsEncoding(FileEncoding source, string text, FileEncoding target, string expected)
    {
        var document = SourceDocument.Decode(SourceDocument.Encode(text, source), out var diagnostic);
        var edit = document.CreateDeclarationEdit(target);

        Assert.Null(diagnostic);
        Assert.Equal(expected, edit is { } value ? TextEdits.Apply(text, [value]) : text);
        Assert.Equal(expected == text, edit is null);
    }

    [Theory]
    [MemberData(nameof(InvalidBytes))]
    public void UnsupportedEncodingIsReported(byte[] bytes)
    {
        SourceDocument.Decode(bytes, out var diagnostic);

        Assert.Equal(DiagnosticCodes.UnsupportedEncoding, diagnostic?.Code);
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("UTF-8")]
    public void MatchingDeclarationIsAccepted(string encoding)
    {
        SourceDocument.Decode(Encoding.UTF8.GetBytes("<?xml version=\"1.0\" encoding=\"" + encoding + "\"?><Grid />"), out var diagnostic);

        Assert.Null(diagnostic);
    }

    [Fact]
    public void HashUsesText()
    {
        var utf8 = SourceDocument.Decode(Encoding.UTF8.GetBytes(Text), out _);
        var utf16 = SourceDocument.Decode(Concat([0xFF, 0xFE], Encoding.Unicode.GetBytes(Text)), out _);

        Assert.Equal(utf8.TextHash, utf16.TextHash);
        Assert.Matches("^sha256:[0-9a-f]{64}$", utf8.TextHash);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(20000)]
    public void HashMatchesUtf8Bytes(int repeat)
    {
        var text = string.Concat(Enumerable.Repeat("a\U0001F600\u3042", repeat)) + "\uD800";
        var expected = "sha256:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

        Assert.Equal(expected, SourceDocument.CreateTextHash(text));
    }

    private static byte[] Concat(byte[] prefix, byte[] body) => [.. prefix, .. body];
}

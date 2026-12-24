namespace BeaverKnife.FormatXaml.Core.Files;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

public sealed class FileFormatterTests
{
    private const string Formatted = "<Grid A=\"1\" B=\"2\" />\n";

    private const string Unformatted = "<Grid   A=\"1\"\n   B=\"2\"/>\n";

    [Fact]
    public void FormattedFileIsWritten()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("A.xaml", Unformatted);

        var result = FormatAndWrite(path);

        Assert.Equal(FileFormatStatus.Formatted, result.Status);
        Assert.NotEmpty(result.Edits);
        Assert.Equal(Formatted, File.ReadAllText(path));
    }

    [Fact]
    public void UnchangedFileIsNotWritten()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("A.xaml", Formatted);
        var time = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, time);

        var result = FormatAndWrite(path);

        Assert.Equal(FileFormatStatus.Unchanged, result.Status);
        Assert.Equal(time, File.GetLastWriteTimeUtc(path));
    }

    [Theory]
    [InlineData(Unformatted, FileFormatStatus.Formatted)]
    [InlineData(Formatted, FileFormatStatus.Unchanged)]
    public void ContentIsCreatedOnRequest(string text, FileFormatStatus expected)
    {
        using var temp = new TempDirectory();
        var path = temp.Write("A.xaml", text);

        var withContent = Format(path, true);
        var withoutContent = Format(path, false);

        Assert.Equal(expected, withContent.Status);
        Assert.Equal(expected, withoutContent.Status);
        Assert.Equal(SourceDocument.Encode(Formatted, FileEncoding.Utf8), withContent.Content?.ToArray());
        Assert.Null(withoutContent.Content);
        Assert.Equal(text, File.ReadAllText(path));
    }

    [Fact]
    public void EncodingIsConvertedWithoutEdits()
    {
        using var temp = new TempDirectory();
        temp.Write(".format-xaml.json", "{ \"encoding\": \"utf-8-bom\" }");
        var path = temp.Write("A.xaml", Formatted);

        var result = FormatAndWrite(path);

        Assert.Equal(FileFormatStatus.Formatted, result.Status);
        Assert.Empty(result.Edits);
        Assert.Equal(FileEncoding.Utf8Bom, result.OutputEncoding);
        Assert.Equal(SourceDocument.Encode(Formatted, FileEncoding.Utf8Bom), File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData("utf-8", FileEncoding.Utf8, "utf-16le", FileEncoding.Utf16Le, "utf-16")]
    [InlineData("utf-16", FileEncoding.Utf16Le, "utf-8", FileEncoding.Utf8, "utf-8")]
    public void ConvertedDeclarationIsMeasured(string declared, FileEncoding source, string name, FileEncoding target, string expected)
    {
        using var temp = new TempDirectory();
        temp.Write(".format-xaml.json", $"{{ \"encoding\": \"{name}\", \"breakElements\": false, \"endOfLine\": \"lf\" }}");
        var path = temp.WriteBytes("A.xaml", SourceDocument.Encode($"<?xml version=\"1.0\"\r\n encoding=\"{declared}\"?><Grid A=\"1\" B=\"2\" C=\"3\" />\r\n", source));

        var result = FormatAndWrite(path);

        Assert.Equal(FileFormatStatus.Formatted, result.Status);
        var indent = new string(' ', $" encoding=\"{expected}\"?><Grid ".Length);
        var text = $"<?xml version=\"1.0\"\n encoding=\"{expected}\"?><Grid A=\"1\"\n{indent}B=\"2\"\n{indent}C=\"3\" />\n";
        Assert.Equal(text, TextEdits.Apply(result.Source!.Text, result.Edits));
        Assert.Equal(SourceDocument.Encode(text, target), File.ReadAllBytes(path));
        Assert.Equal(FileFormatStatus.Unchanged, FormatAndWrite(path).Status);
    }

    [Theory]
    [InlineData("<Grid>\n", "{}", DiagnosticCodes.InvalidStructure)]
    [InlineData(Unformatted, "{ \"unknown\": 1 }", DiagnosticCodes.InvalidConfiguration)]
    public void FailedFileIsNotWritten(string text, string configuration, string code)
    {
        using var temp = new TempDirectory();
        temp.Write(".format-xaml.json", configuration);
        var path = temp.Write("A.xaml", text);

        var result = FormatAndWrite(path);

        Assert.Equal(FileFormatStatus.Failed, result.Status);
        Assert.Equal(code, Assert.Single(result.Diagnostics).Code);
        Assert.Equal(text, File.ReadAllText(path));
    }

    [Fact]
    public void MissingFileIsReported()
    {
        using var temp = new TempDirectory();

        var result = FormatAndWrite(temp.Combine("A.xaml"));

        Assert.Equal(FileFormatStatus.Failed, result.Status);
        Assert.Equal(DiagnosticCodes.IoError, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void ReadOnlyFileIsReportedOnlyWhenChanged()
    {
        using var temp = new TempDirectory();
        var formatted = temp.Write("A.xaml", Formatted);
        var unformatted = temp.Write("B.xaml", Unformatted);
        File.SetAttributes(formatted, FileAttributes.ReadOnly);
        File.SetAttributes(unformatted, FileAttributes.ReadOnly);
        try
        {
            Assert.Equal(FileFormatStatus.Unchanged, FormatAndWrite(formatted).Status);
            Assert.Equal(DiagnosticCodes.NotWritable, Assert.Single(FormatAndWrite(unformatted).Diagnostics).Code);
        }
        finally
        {
            File.SetAttributes(formatted, FileAttributes.Normal);
            File.SetAttributes(unformatted, FileAttributes.Normal);
        }
    }

    private static FileFormatResult FormatAndWrite(string path) =>
        FileFormatter.FormatAndWrite(path, OptionsResolver.Resolve(path), TestContext.Current.CancellationToken);

    private static FileFormatResult Format(string path, bool createContent) =>
        FileFormatter.Format(path, OptionsResolver.Resolve(path), createContent, TestContext.Current.CancellationToken);
}

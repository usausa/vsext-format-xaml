namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Tools.Files;

public sealed class FileEncodingTests
{
    private const string Formatted = "<Grid A=\"1\" B=\"2\" />\n";

    private const string Unformatted = "<Grid   A=\"1\"\n   B=\"2\"/>\n";

    [Theory]
    [InlineData(FileEncoding.Utf16Le, "utf-16", "utf-8", FileEncoding.Utf8, "utf-8", "utf-16le -> utf-8")]
    [InlineData(FileEncoding.Utf8, "utf-8", "utf-8-bom", FileEncoding.Utf8Bom, "utf-8", "utf-8 -> utf-8-bom")]
    [InlineData(FileEncoding.Utf8Bom, "UTF-8", "utf-16be", FileEncoding.Utf16Be, "utf-16", "utf-8-bom -> utf-16be")]
    [InlineData(FileEncoding.Utf16Be, "utf-16", "utf-16le", FileEncoding.Utf16Le, "utf-16", "utf-16be -> utf-16le")]
    [InlineData(FileEncoding.Utf16Le, "utf-16le", "utf-16be", FileEncoding.Utf16Be, "utf-16", "utf-16le -> utf-16be")]
    public async Task WriteConvertsEncoding(FileEncoding source, string declared, string name, FileEncoding target, string expected, string change)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "encoding": "{{name}}" }""");
        var path = temp.WriteBytes("MainPage.xaml", SourceDocument.Encode(Declare(declared), source));

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("MainPage.xaml: formatted (encoding " + change + ")", result.Output, StringComparison.Ordinal);
        Assert.Equal(SourceDocument.Encode(Declare(expected), target), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await CliRunner.RunAsync(temp.Path, "check")).ExitCode);
    }

    [Fact]
    public async Task CheckReportsEncodingChange()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-8-bom" }""");
        var path = temp.Write("MainPage.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("MainPage.xaml: needs formatting (encoding utf-8 -> utf-8-bom)", result.Output, StringComparison.Ordinal);
        Assert.Equal(Encoding.UTF8.GetBytes(Formatted), await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task MatchingEncodingIsUnchanged()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-16le" }""");
        temp.WriteBytes("MainPage.xaml", SourceDocument.Encode(Formatted, FileEncoding.Utf16Le));

        var result = await CliRunner.RunAsync(temp.Path, "check");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("1 files: 1 unchanged", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JsonReportsEncodings()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-8" }""");
        temp.WriteBytes("A.xaml", SourceDocument.Encode(Declare("utf-16"), FileEncoding.Utf16Le));
        temp.Write("B.xaml", Formatted);
        temp.Write("C.xaml", "<Grid>\n");

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var files = document.RootElement.GetProperty("files").EnumerateArray().ToDictionary(static x => x.GetProperty("path").GetString()!, StringComparer.Ordinal);
        AssertFile(files["A.xaml"], "needs_formatting", "utf-16le", "utf-8");
        var edit = Assert.Single(files["A.xaml"].GetProperty("edits").EnumerateArray());
        Assert.Equal(30, edit.GetProperty("offset").GetInt32());
        Assert.Equal(6, edit.GetProperty("length").GetInt32());
        Assert.Equal("utf-8", edit.GetProperty("replacement").GetString());
        AssertFile(files["B.xaml"], "unchanged", "utf-8", "utf-8");
        AssertFile(files["C.xaml"], "error", "utf-8", null);
    }

    [Theory]
    [InlineData(FileEncoding.Utf8, "<Grid />\n", "utf-8-bom", "encoding MainPage.xaml: utf-8 -> utf-8-bom\n--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,1 +1,1 @@\n-<Grid />\n+\uFEFF<Grid />\n")]
    [InlineData(FileEncoding.Utf8, " <Grid />\n", "utf-8-bom", "encoding MainPage.xaml: utf-8 -> utf-8-bom\n--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,1 +1,1 @@\n- <Grid />\n+\uFEFF<Grid />\n")]
    [InlineData(FileEncoding.Utf8Bom, "<Grid />\n", "utf-8", "encoding MainPage.xaml: utf-8-bom -> utf-8\n--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,1 +1,1 @@\n-\uFEFF<Grid />\n+<Grid />\n")]
    [InlineData(FileEncoding.Utf8Bom, "<Grid   />\n", "utf-8-bom", "--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,1 +1,1 @@\n-\uFEFF<Grid   />\n+\uFEFF<Grid />\n")]
    [InlineData(FileEncoding.Utf16Le, "<Grid />\n", "utf-16be", "encoding MainPage.xaml: utf-16le -> utf-16be\n")]
    public async Task DiffShowsEncodingChange(FileEncoding source, string text, string name, string expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "encoding": "{{name}}" }""");
        temp.WriteBytes("MainPage.xaml", SourceDocument.Encode(text, source));

        var result = await CliRunner.RunAsync(temp.Path, "format", "--dry-run", "--format", "diff");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, result.Output);
    }

    [Fact]
    public async Task StdoutUsesEncoding()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-16le" }""");

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(SourceDocument.Encode(Formatted, FileEncoding.Utf16Le), result.Content.ToArray());
    }

    [Fact]
    public async Task WriteNormalizesLineEndings()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "endOfLine": "crlf", "insertFinalNewline": true }""");
        var path = temp.Write("MainPage.xaml", "<Grid>\n<Button />\r</Grid>");

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("<Grid>\r\n    <Button />\r\n</Grid>\r\n", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    private static string Declare(string encoding) => "<?xml version=\"1.0\" encoding=\"" + encoding + "\"?>\n<Grid />\n";

    private static void AssertFile(JsonElement file, string status, string? sourceEncoding, string? outputEncoding)
    {
        Assert.Equal(status, file.GetProperty("status").GetString());
        Assert.Equal(sourceEncoding, file.GetProperty("sourceEncoding").GetString());
        Assert.Equal(outputEncoding, file.GetProperty("outputEncoding").GetString());
    }
}

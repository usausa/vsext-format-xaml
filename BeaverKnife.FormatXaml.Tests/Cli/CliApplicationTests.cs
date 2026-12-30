namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Files;

public sealed class CliApplicationTests
{
    private const string Formatted = "<Grid A=\"1\" B=\"2\" />\n";

    private const string Unformatted = "<Grid   A=\"1\"\n   B=\"2\"/>\n";

    private const string Invalid = "<Grid>\n";

    private const string InvalidConfigurationPath = "Sub/" + ConfigurationKeys.FileName;

    [Fact]
    public async Task CheckReturnsZeroWhenFormatted()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", ".");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("1 files: 1 unchanged", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CheckReturnsOneWhenFormattingIsNeeded()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("MainPage.xaml: needs formatting", result.Output, StringComparison.Ordinal);
        Assert.Equal(Unformatted, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task DryRunDoesNotWrite()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "format", "--dry-run");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Unformatted, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WriteFormatsFiles()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("MainPage.xaml: formatted", result.Output, StringComparison.Ordinal);
        Assert.Equal(Formatted, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(0, (await CliRunner.RunAsync(temp.Path, "check")).ExitCode);
    }

    [Fact]
    public async Task WritePreservesByteOrderMarkAndLineBreaks()
    {
        using var temp = new TempDirectory();
        var bom = new byte[] { 0xEF, 0xBB, 0xBF };
        var path = temp.WriteBytes("MainPage.xaml", [.. bom, .. "<Grid   A=\"1\"/>\r\n<!-- a -->\n"u8]);

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        var actual = await File.ReadAllBytesAsync(path, TestContext.Current.CancellationToken);
        byte[] expected = [.. bom, .. "<Grid A=\"1\" />\r\n<!-- a -->\n"u8];
        Assert.Equal(expected, actual);
    }

    [Fact]
    public async Task WriteContinuesAfterFailure()
    {
        using var temp = new TempDirectory();
        var invalid = temp.Write("A.xaml", Invalid);
        var valid = temp.Write("B.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("A.xaml(", result.Output, StringComparison.Ordinal);
        Assert.Equal(Invalid, await File.ReadAllTextAsync(invalid, TestContext.Current.CancellationToken));
        Assert.Equal(Formatted, await File.ReadAllTextAsync(valid, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ErrorTakesPriorityOverDifferences()
    {
        using var temp = new TempDirectory();
        temp.Write("A.xaml", Invalid);
        temp.Write("B.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check");

        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public async Task JsonEditsReproduceFormattedText()
    {
        using var temp = new TempDirectory();
        temp.Write("Views/MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");

        Assert.Equal(1, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("check", root.GetProperty("command").GetString());
        var file = root.GetProperty("files")[0];
        Assert.Equal("Views/MainPage.xaml", file.GetProperty("path").GetString());
        Assert.Equal("needs_formatting", file.GetProperty("status").GetString());
        Assert.StartsWith("sha256:", file.GetProperty("sourceTextHash").GetString(), StringComparison.Ordinal);
        var builder = new StringBuilder(Unformatted);
        foreach (var edit in file.GetProperty("edits").EnumerateArray().Reverse())
        {
            builder.Remove(edit.GetProperty("offset").GetInt32(), edit.GetProperty("length").GetInt32());
            builder.Insert(edit.GetProperty("offset").GetInt32(), edit.GetProperty("replacement").GetString());
        }

        Assert.Equal(Formatted, builder.ToString());
        Assert.Equal(1, root.GetProperty("summary").GetProperty("needsFormatting").GetInt32());
        Assert.Empty(result.Error);
    }

    [Fact]
    public async Task JsonReportsFileDiagnostics()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Invalid);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var file = document.RootElement.GetProperty("files")[0];
        Assert.Equal("error", file.GetProperty("status").GetString());
        Assert.Equal("XAMLFORMAT100", file.GetProperty("diagnostics")[0].GetProperty("code").GetString());
        Assert.Equal(0, file.GetProperty("edits").GetArrayLength());
    }

    [Fact]
    public async Task DiffShowsChanges()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", "<Window>\n<Grid   A=\"1\"/>\n</Window>\n");

        var result = await CliRunner.RunAsync(temp.Path, "format", "--dry-run", "--format", "diff");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            "--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,3 +1,3 @@\n <Window>\n-<Grid   A=\"1\"/>\n+    <Grid A=\"1\" />\n </Window>\n",
            result.Output);
    }

    [Fact]
    public async Task DiffMarksMissingFinalLineBreak()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", "<Grid   A=\"1\"/>");

        var result = await CliRunner.RunAsync(temp.Path, "format", "--dry-run", "--format", "diff");

        Assert.Equal(
            "--- a/MainPage.xaml\n+++ b/MainPage.xaml\n@@ -1,1 +1,1 @@\n-<Grid   A=\"1\"/>\n\\ No newline at end of file\n+<Grid A=\"1\" />\n\\ No newline at end of file\n",
            result.Output);
    }

    [Fact]
    public async Task StdinIsChecked()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), TestContext.Current.CancellationToken, "check", "-", "--stdin-filename", "Views/MainPage.xaml");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Views/MainPage.xaml: needs formatting", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(temp.Combine("Views/MainPage.xaml")));
    }

    [Fact]
    public async Task LargeStdinIsDecoded()
    {
        using var temp = new TempDirectory();
        var text = "<StackPanel>\n" + string.Concat(Enumerable.Repeat("    <Grid Tag=\"\U0001F600\u3042\" />\n", 4000)) + "</StackPanel>\n";
        byte[] bytes = [0xFF, 0xFE, .. Encoding.Unicode.GetBytes(text)];

        var result = await CliRunner.RunAsync(temp.Path, bytes, TestContext.Current.CancellationToken, "check", "-", "--stdin-filename", "MainPage.xaml", "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var file = document.RootElement.GetProperty("files")[0];
        Assert.Equal("unchanged", file.GetProperty("status").GetString());
        Assert.Equal(SourceDocument.CreateTextHash(text), file.GetProperty("sourceTextHash").GetString());
    }

    [Fact]
    public async Task StdoutWritesFormattedText()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "Views/MainPage.xaml", "--stdout");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(Encoding.UTF8.GetBytes(Formatted), result.Content.ToArray());
        Assert.Empty(result.Output);
        Assert.Empty(result.Error);
        Assert.False(File.Exists(temp.Combine("Views/MainPage.xaml")));
    }

    [Fact]
    public async Task StdoutWritesUnchangedText()
    {
        using var temp = new TempDirectory();
        var input = Encoding.UTF8.GetBytes(Formatted);

        var result = await CliRunner.RunAsync(temp.Path, input, TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(input, result.Content.ToArray());
        Assert.Empty(result.Error);
    }

    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public async Task StdoutPreservesEncoding(string name)
    {
        using var temp = new TempDirectory();
        var encoding = Encoding.GetEncoding(name);
        byte[] input = [.. encoding.GetPreamble(), .. encoding.GetBytes(Unformatted)];
        byte[] expected = [.. encoding.GetPreamble(), .. encoding.GetBytes(Formatted)];

        var result = await CliRunner.RunAsync(temp.Path, input, TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, result.Content.ToArray());
    }

    [Fact]
    public async Task StdoutWritesInputOfExcludedFile()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated" ] }""");
        var input = Encoding.UTF8.GetBytes(Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, input, TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "Generated/Page.xaml", "--stdout");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(input, result.Content.ToArray());
        Assert.Contains("warning XAMLFORMAT401: The file is excluded by .format-xaml.json.", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StdoutWritesNothingOnError()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Invalid), TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(2, result.ExitCode);
        Assert.True(result.Content.IsEmpty);
        Assert.Empty(result.Output);
        Assert.Contains("MainPage.xaml(", result.Error, StringComparison.Ordinal);
        Assert.Contains("XAMLFORMAT100", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StdoutWritesNothingOnConfigurationError()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "indentSize": "zero" }""");

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), TestContext.Current.CancellationToken, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(2, result.ExitCode);
        Assert.True(result.Content.IsEmpty);
        Assert.Contains("XAMLFORMAT200", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StdoutWritesNothingWhenCanceled()
    {
        using var temp = new TempDirectory();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), cancellation.Token, "format", "-", "--stdin-filename", "MainPage.xaml", "--stdout");

        Assert.Equal(130, result.ExitCode);
        Assert.True(result.Content.IsEmpty);
    }

    [Fact]
    public async Task UndeclaredPrefixesAreFormatted()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("MainPage.xaml", "<ContentPage x:Name=\"Page\"   Title=\"A\">\n    <controls:TagView/>\n</ContentPage>\n");

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("<ContentPage x:Name=\"Page\" Title=\"A\">\n    <controls:TagView />\n</ContentPage>\n", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NoTargetIsError()
    {
        using var temp = new TempDirectory();
        temp.Write("Readme.txt", "text");

        var result = await CliRunner.RunAsync(temp.Path, "check");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("XAMLFORMAT401", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingPathIsError()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "MainPage.xaml", "Missing.xaml");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("Missing.xaml: error XAMLFORMAT401", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("format")]
    [InlineData("format --dry-run --write")]
    [InlineData("check --write")]
    [InlineData("check --format diff")]
    [InlineData("format --write --format diff")]
    [InlineData("format --dry-run --format sarif")]
    [InlineData("config show MainPage.xaml --format sarif")]
    [InlineData("config migrate Settings.XamlStyler --format sarif")]
    [InlineData("check -")]
    [InlineData("check - MainPage.xaml --stdin-filename MainPage.xaml")]
    [InlineData("format - --write --stdin-filename MainPage.xaml")]
    [InlineData("check MainPage.xaml --stdin-filename MainPage.xaml")]
    [InlineData("format --stdout")]
    [InlineData("format - --stdout")]
    [InlineData("format - --stdout --dry-run --stdin-filename MainPage.xaml")]
    [InlineData("format - --stdout --format text --stdin-filename MainPage.xaml")]
    [InlineData("check - --stdout --stdin-filename MainPage.xaml")]
    [InlineData("check --format xml")]
    [InlineData("check --dialect maui11")]
    [InlineData("unknown")]
    public async Task InvalidArgumentsReturnTwo(string arguments)
    {
        using var temp = new TempDirectory();
        var path = temp.Write("MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, arguments.Split(' '));

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("XAMLFORMAT400", result.Error, StringComparison.Ordinal);
        Assert.Equal(Unformatted, await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task InvalidArgumentsAreReportedAsJson()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, "format", "--format", "json");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal("format", document.RootElement.GetProperty("command").GetString());
        Assert.Equal("XAMLFORMAT400", document.RootElement.GetProperty("diagnostics")[0].GetProperty("code").GetString());
        Assert.Empty(result.Error);
    }

    [Fact]
    public async Task CancellationReturns130()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Unformatted);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var result = await CliRunner.RunAsync(temp.Path, [], cancellation.Token, "format", "--write");

        Assert.Equal(130, result.ExitCode);
        Assert.Equal(Unformatted, await File.ReadAllTextAsync(temp.Combine("MainPage.xaml"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task CancellationStopsWaitingForStandardInput()
    {
        using var temp = new TempDirectory();
        using var cancellation = new CancellationTokenSource();
        var started = new TaskCompletionSource();
        var closed = new TaskCompletionSource();
        var task = CliRunner.RunAsync(
            temp.Path,
            () =>
            {
                started.SetResult();
                closed.Task.Wait(CancellationToken.None);
                return [];
            },
            cancellation.Token,
            "check",
            "-",
            "--stdin-filename",
            "MainPage.xaml");
        await started.Task.WaitAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        await cancellation.CancelAsync();
        var completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken)).ConfigureAwait(true);
        closed.SetResult();

        Assert.Same(task, completed);
        Assert.Equal(130, (await task.ConfigureAwait(true)).ExitCode);
    }

    [Fact]
    public async Task UnexpectedExceptionIsInternalError()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, static () => throw new InvalidOperationException("Failed to read."), TestContext.Current.CancellationToken, "check", "-", "--stdin-filename", "MainPage.xaml");

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Output);
        Assert.StartsWith("error XAMLFORMAT900: System.InvalidOperationException: Failed to read.", result.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludedFilesAreSkipped()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated" ] }""");
        temp.Write("MainPage.xaml", Formatted);
        var excluded = temp.Write("Generated/Page.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "format", "--write");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("1 files: 1 unchanged", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("warning", result.Output, StringComparison.Ordinal);
        Assert.Equal(Unformatted, await File.ReadAllTextAsync(excluded, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ExcludedExplicitFileIsReported()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated" ] }""");
        temp.Write("Generated/Page.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "Generated/Page.xaml");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("warning XAMLFORMAT401: The file is excluded by .format-xaml.json.", result.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("No target files.", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludedExplicitFileIsReportedWithExcludeOption()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "MainPage.xaml", "--exclude", "*.xaml");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("warning XAMLFORMAT401: The file is excluded by --exclude.", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludedStandardInputIsReported()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated" ] }""");

        var result = await CliRunner.RunAsync(temp.Path, Encoding.UTF8.GetBytes(Unformatted), TestContext.Current.CancellationToken, "check", "-", "--stdin-filename", "Generated/Page.xaml");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("warning XAMLFORMAT401: The file is excluded by .format-xaml.json.", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExcludedFileDoesNotHideMissingPath()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated" ] }""");
        temp.Write("Generated/Page.xaml", Unformatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "Generated/Page.xaml", "Missing.xaml");

        Assert.Equal(2, result.ExitCode);
    }

    [Fact]
    public async Task ConfigShowReportsOrigins()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, "{\n  \"indentSize\": 2,\n  \"exclude\": [ \"Generated\" ]\n}\n");

        var result = await CliRunner.RunAsync(temp.Path, "config", "show", "Generated/Page.xaml", "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal("config show", document.RootElement.GetProperty("command").GetString());
        Assert.Equal(ConfigurationKeys.FileName, document.RootElement.GetProperty("configurationPath").GetString());
        Assert.True(document.RootElement.GetProperty("excluded").GetBoolean());
        var values = document.RootElement.GetProperty("values").EnumerateArray().ToDictionary(static x => x.GetProperty("key").GetString()!);
        Assert.Equal("file", values[ConfigurationKeys.IndentSize].GetProperty("origin").GetString());
        Assert.Equal(ConfigurationKeys.FileName, values[ConfigurationKeys.IndentSize].GetProperty("path").GetString());
        Assert.Equal(2, values[ConfigurationKeys.IndentSize].GetProperty("line").GetInt32());
        Assert.Equal(2, values[ConfigurationKeys.IndentSize].GetProperty("value").GetInt32());
        Assert.Equal(["Generated"], values[ConfigurationKeys.Exclude].GetProperty("value").EnumerateArray().Select(static x => x.GetString()));
        Assert.Equal("attributes", values[ConfigurationKeys.WrapMode].GetProperty("value").GetString());
        Assert.Equal("default", values[ConfigurationKeys.WrapMode].GetProperty("origin").GetString());
        Assert.True(values[ConfigurationKeys.IndentElements].GetProperty("value").GetBoolean());
        Assert.Equal(JsonValueKind.Null, values[ConfigurationKeys.MaxLineLength].GetProperty("value").ValueKind);
        Assert.Contains("TextBlock", values[ConfigurationKeys.InlineElements].GetProperty("value").EnumerateArray().Select(static x => x.GetString()));
    }

    [Fact]
    public async Task ConfigShowReportsInvalidConfiguration()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "indentSize": "zero" }""");

        var result = await CliRunner.RunAsync(temp.Path, "config", "show", "MainPage.xaml");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("XAMLFORMAT200", result.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("check")]
    [InlineData("format --write")]
    [InlineData("format --dry-run --format diff")]
    public async Task ConfigurationErrorIsReportedOnceWithDisplayPath(string arguments)
    {
        using var temp = new TempDirectory();
        WriteInvalidConfiguration(temp);

        var result = await CliRunner.RunAsync(temp.Path, arguments.Split(' '));

        Assert.Equal(2, result.ExitCode);
        var lines = (result.Output + result.Error).ReplaceLineEndings("\n").Split('\n');
        var line = Assert.Single(lines, static x => x.Contains("XAMLFORMAT200", StringComparison.Ordinal));
        Assert.StartsWith(InvalidConfigurationPath + "(2): error XAMLFORMAT200: ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task JsonReportsConfigurationErrorWithDisplayPath()
    {
        using var temp = new TempDirectory();
        WriteInvalidConfiguration(temp);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "json");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var files = document.RootElement.GetProperty("files").EnumerateArray().ToList();
        Assert.Equal(2, files.Count);
        Assert.All(files, static x => Assert.Equal(InvalidConfigurationPath, x.GetProperty("diagnostics")[0].GetProperty("location").GetProperty("path").GetString()));
    }

    [Fact]
    public async Task ConfigShowReportsConfigurationErrorWithDisplayPath()
    {
        using var temp = new TempDirectory();
        WriteInvalidConfiguration(temp);

        var text = await CliRunner.RunAsync(temp.Path, "config", "show", "Sub/A.xaml");
        var json = await CliRunner.RunAsync(temp.Path, "config", "show", "Sub/A.xaml", "--format", "json");

        Assert.Equal(2, text.ExitCode);
        Assert.Contains(InvalidConfigurationPath + "(2): error XAMLFORMAT200: ", text.Output, StringComparison.Ordinal);
        Assert.Equal(2, json.ExitCode);
        using var document = JsonDocument.Parse(json.Output);
        Assert.Equal(InvalidConfigurationPath, document.RootElement.GetProperty("diagnostics")[0].GetProperty("location").GetProperty("path").GetString());
    }

    [Fact]
    public async Task VersionIsPrinted()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, "--version");

        Assert.Equal(0, result.ExitCode);
        Assert.DoesNotContain("+", result.Output, StringComparison.Ordinal);
    }

    private static void WriteInvalidConfiguration(TempDirectory temp)
    {
        temp.Write(InvalidConfigurationPath, "{\n  \"indentSize\": \"zero\"\n}\n");
        temp.Write("Sub/A.xaml", Formatted);
        temp.Write("Sub/B.xaml", Formatted);
    }
}

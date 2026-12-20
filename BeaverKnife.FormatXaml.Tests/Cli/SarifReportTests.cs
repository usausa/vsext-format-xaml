namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Tools.Reports;

public sealed class SarifReportTests
{
    private const string Formatted = "<Grid A=\"1\" B=\"2\" />\n";

    private const string Unformatted = "<Grid   A=\"1\"\n   B=\"2\"/>\n";

    [Fact]
    public async Task FilesThatNeedFormattingAreResults()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("Views/a b#%\u3042.xaml", Unformatted);
        temp.Write("C.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "sarif");

        Assert.Equal(1, result.ExitCode);
        Assert.Empty(result.Error);
        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal("2.1.0", document.RootElement.GetProperty("version").GetString());
        var run = Assert.Single(document.RootElement.GetProperty("runs").EnumerateArray());
        var driver = run.GetProperty("tool").GetProperty("driver");
        Assert.Equal("format-xaml", driver.GetProperty("name").GetString());
        Assert.Equal(DiagnosticCodes.FormattingRequired, Assert.Single(driver.GetProperty("rules").EnumerateArray()).GetProperty("id").GetString());
        var invocation = run.GetProperty("invocations")[0];
        Assert.True(invocation.GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(1, invocation.GetProperty("exitCode").GetInt32());
        Assert.Equal(new Uri(temp.Path + Path.DirectorySeparatorChar).AbsoluteUri, run.GetProperty("originalUriBaseIds").GetProperty("%SRCROOT%").GetProperty("uri").GetString());
        Assert.Equal("utf16CodeUnits", run.GetProperty("columnKind").GetString());
        var item = Assert.Single(run.GetProperty("results").EnumerateArray());
        Assert.Equal(DiagnosticCodes.FormattingRequired, item.GetProperty("ruleId").GetString());
        Assert.Equal("warning", item.GetProperty("level").GetString());
        Assert.Equal("The file needs formatting.", item.GetProperty("message").GetProperty("text").GetString());
        var location = item.GetProperty("locations")[0].GetProperty("physicalLocation");
        Assert.Equal("Views/a%20b%23%25%E3%81%82.xaml", location.GetProperty("artifactLocation").GetProperty("uri").GetString());
        Assert.Equal(Path.GetFullPath(path), ResolvePath(run, location));
        Assert.Equal(1, location.GetProperty("region").GetProperty("startLine").GetInt32());
        Assert.Equal(7, location.GetProperty("region").GetProperty("startColumn").GetInt32());
    }

    [Theory]
    [InlineData("<Window>\n<Grid/>\n</Window>\n", 2, 1)]
    [InlineData("<Window>\r\n<Grid/>\r\n</Window>\r\n", 2, 1)]
    [InlineData("<Window>\n        <Grid />\n</Window>\n", 2, 5)]
    [InlineData("<Grid A=\"1\"/>\n", 1, 12)]
    public async Task ResultIsAtFirstDifference(string text, int line, int column)
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", text);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "sarif");

        Assert.Equal(1, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var region = document.RootElement.GetProperty("runs")[0].GetProperty("results")[0].GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region");
        Assert.Equal(line, region.GetProperty("startLine").GetInt32());
        Assert.Equal(column, region.GetProperty("startColumn").GetInt32());
    }

    [Fact]
    public async Task EncodingChangeIsAtFileStart()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "encoding": "utf-8-bom" }""");
        temp.Write("MainPage.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "sarif");

        Assert.Equal(1, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var region = document.RootElement.GetProperty("runs")[0].GetProperty("results")[0].GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("region");
        Assert.Equal(1, region.GetProperty("startLine").GetInt32());
        Assert.Equal(1, region.GetProperty("startColumn").GetInt32());
    }

    [Fact]
    public async Task DiagnosticsAreResults()
    {
        using var temp = new TempDirectory();
        temp.Write("A.xaml", "<Grid>\n");
        temp.Write("Invalid/" + ConfigurationKeys.FileName, "{\n  \"indentSize\": 0\n}\n");
        temp.Write("Invalid/B.xaml", Formatted);
        temp.Write("Invalid/C.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "--format", "sarif");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var run = document.RootElement.GetProperty("runs")[0];
        Assert.False(run.GetProperty("invocations")[0].GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(
            [DiagnosticCodes.InvalidStructure, DiagnosticCodes.InvalidConfiguration],
            run.GetProperty("tool").GetProperty("driver").GetProperty("rules").EnumerateArray().Select(static x => x.GetProperty("id").GetString()));
        var results = run.GetProperty("results").EnumerateArray().ToList();
        Assert.Equal(2, results.Count);
        Assert.Equal(DiagnosticCodes.InvalidStructure, results[0].GetProperty("ruleId").GetString());
        Assert.Equal("error", results[0].GetProperty("level").GetString());
        var structure = results[0].GetProperty("locations")[0].GetProperty("physicalLocation");
        Assert.Equal("A.xaml", structure.GetProperty("artifactLocation").GetProperty("uri").GetString());
        Assert.Equal(2, structure.GetProperty("region").GetProperty("startLine").GetInt32());
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, results[1].GetProperty("ruleId").GetString());
        var configuration = results[1].GetProperty("locations")[0].GetProperty("physicalLocation");
        Assert.Equal("Invalid/" + ConfigurationKeys.FileName, configuration.GetProperty("artifactLocation").GetProperty("uri").GetString());
        Assert.Equal(2, configuration.GetProperty("region").GetProperty("startLine").GetInt32());
    }

    [Fact]
    public async Task RunDiagnosticsAreNotifications()
    {
        using var temp = new TempDirectory();
        temp.Write("MainPage.xaml", Formatted);

        var result = await CliRunner.RunAsync(temp.Path, "check", "MainPage.xaml", "Missing.xaml", "--format", "sarif");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var run = document.RootElement.GetProperty("runs")[0];
        Assert.Equal(0, run.GetProperty("results").GetArrayLength());
        var driver = run.GetProperty("tool").GetProperty("driver");
        Assert.Equal(0, driver.GetProperty("rules").GetArrayLength());
        Assert.Equal(DiagnosticCodes.NoTarget, Assert.Single(driver.GetProperty("notifications").EnumerateArray()).GetProperty("id").GetString());
        var invocation = run.GetProperty("invocations")[0];
        Assert.False(invocation.GetProperty("executionSuccessful").GetBoolean());
        var notification = Assert.Single(invocation.GetProperty("toolExecutionNotifications").EnumerateArray());
        Assert.Equal(DiagnosticCodes.NoTarget, notification.GetProperty("descriptor").GetProperty("id").GetString());
        Assert.Equal("error", notification.GetProperty("level").GetString());
        Assert.Equal("Missing.xaml", notification.GetProperty("locations")[0].GetProperty("physicalLocation").GetProperty("artifactLocation").GetProperty("uri").GetString());
    }

    [Theory]
    [InlineData("check", "--format", "sarif")]
    [InlineData("check", "--format", "sarif", "--write")]
    public async Task ResultsAreAbsentWhenNoFileIsChecked(params string[] args)
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, args);

        Assert.Equal(2, result.ExitCode);
        Assert.Empty(result.Error);
        using var document = JsonDocument.Parse(result.Output);
        var run = document.RootElement.GetProperty("runs")[0];
        Assert.False(run.TryGetProperty("results", out _));
        var invocation = run.GetProperty("invocations")[0];
        Assert.False(invocation.GetProperty("executionSuccessful").GetBoolean());
        Assert.Equal(2, invocation.GetProperty("exitCode").GetInt32());
        Assert.NotEmpty(invocation.GetProperty("toolExecutionNotifications").EnumerateArray());
    }

    [Fact]
    public async Task PathsOutsideCurrentDirectoryAreAbsolute()
    {
        using var temp = new TempDirectory();
        var path = temp.Write("A.xaml", Unformatted);
        var work = Directory.CreateDirectory(temp.Combine("Work")).FullName;

        var result = await CliRunner.RunAsync(work, "check", "../A.xaml", "--format", "sarif");

        Assert.Equal(1, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var run = document.RootElement.GetProperty("runs")[0];
        var location = run.GetProperty("results")[0].GetProperty("locations")[0].GetProperty("physicalLocation");
        var artifact = location.GetProperty("artifactLocation");
        Assert.False(artifact.TryGetProperty("uriBaseId", out _));
        Assert.Equal(new Uri(path).AbsoluteUri, artifact.GetProperty("uri").GetString());
        Assert.Equal(Path.GetFullPath(path), ResolvePath(run, location));
    }

    [Fact]
    public void AllCodesHaveDescriptors()
    {
        var codes = typeof(DiagnosticCodes).GetFields().Select(static x => (string)x.GetRawConstantValue()!).ToList();
        var diagnostics = codes.Select(static x => new Diagnostic(x, DiagnosticSeverity.Error, "Message.", null, null, null, null)).ToList();
        using var writer = new StringWriter();

        SarifReportWriter.Write(writer, new CliResult("check", [], diagnostics), Path.GetTempPath(), 2, "1.0.0");

        using var document = JsonDocument.Parse(writer.ToString());
        var descriptors = document.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver").GetProperty("notifications").EnumerateArray().ToList();
        Assert.Equal(codes.Order(StringComparer.Ordinal), descriptors.Select(static x => x.GetProperty("id").GetString()));
        Assert.All(descriptors, static x => Assert.NotEmpty(x.GetProperty("name").GetString()!));
        Assert.All(descriptors, static x => Assert.NotEmpty(x.GetProperty("shortDescription").GetProperty("text").GetString()!));
    }

    private static string ResolvePath(JsonElement run, JsonElement physicalLocation)
    {
        var artifact = physicalLocation.GetProperty("artifactLocation");
        var uri = new Uri(artifact.GetProperty("uri").GetString()!, UriKind.RelativeOrAbsolute);
        if (artifact.TryGetProperty("uriBaseId", out var baseId))
        {
            var root = run.GetProperty("originalUriBaseIds").GetProperty(baseId.GetString()!).GetProperty("uri").GetString()!;
            uri = new Uri(new Uri(root), uri);
        }

        return uri.LocalPath;
    }
}

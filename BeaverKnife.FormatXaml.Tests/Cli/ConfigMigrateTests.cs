namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Schemas;

public sealed class ConfigMigrateTests
{
    private const string SettingsFileName = "Settings.XamlStyler";

    private const string Settings = """
        {
          // comment
          "AttributesTolerance": 1,
          "KeepFirstAttributeOnSameLine": true,
          "NewlineExemptionElements": "
            Setter, GradientStop",
          "SeparateByGroups": true,
          "AttributeOrderingRuleGroups": [
            "xmlns, xmlns:*",
            "x:Name, Name",
            "*",
            "*:*",
          ],
          "ReorderVSM": "first",
          "ThicknessSeparator": 0,
          "IndentSize": 4,
          "Unknown": 1,
        }
        """;

    [Fact]
    public async Task OutputIsWrittenAndResolved()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, Settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--output", ConfigurationKeys.FileName);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("output = " + ConfigurationKeys.FileName, result.Output, StringComparison.Ordinal);
        var resolved = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));
        Assert.Empty(resolved.Diagnostics);
        var options = Assert.IsType<FormatterOptions>(resolved.Options);
        Assert.Equal(4, options.IndentSize);
        Assert.Equal(1, options.MaxAttributesOnOneLine);
        Assert.Equal(1, options.MaxAttributesPerLine);
        Assert.True(options.FirstAttributeOnSameLine);
        Assert.True(options.FillFirstLine);
        Assert.Equal(["Setter", "GradientStop"], options.NoWrapElements);
        Assert.True(options.SeparateAttributeGroups);
        Assert.Equal(["xmlns, xmlns:*", "x:Name, Name", "*", "*:*"], options.AttributeGroups);
        Assert.True(options.SortAttributes);
        Assert.True(options.SortAttributesByName);
        Assert.Null(options.MaxLineLength);
        Assert.True(options.IndentElements);
        Assert.True(options.BreakElements);
        Assert.Null(options.MaxBlankLines);
        Assert.Equal(CollapseEmptyElements.Whitespace, options.CollapseEmptyElements);
    }

    [Fact]
    public async Task TextReportShowsItemsAndConfiguration()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, Settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("converted   AttributesTolerance = 1 (line 3) -> maxAttributesOnOneLine = 1", result.Output, StringComparison.Ordinal);
        Assert.Contains("converted   NewlineExemptionElements = \"Setter, GradientStop\" (line 5) -> noWrapElements = [2 items]: Line breaks in the string were accepted.", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate AttributeOrderingRuleGroups = [4 items] (line 8)", result.Output, StringComparison.Ordinal);
        Assert.Contains("unsupported ReorderVSM = First (line 14)", result.Output, StringComparison.Ordinal);
        Assert.Contains("ignored     ThicknessSeparator = None (line 15)", result.Output, StringComparison.Ordinal);
        Assert.Contains("unsupported FormatMarkupExtension = true (default)", result.Output, StringComparison.Ordinal);
        Assert.Contains("unknown     Unknown = 1 (line 17)", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate (element layout) = always (default) -> indentElements = true, breakElements = true, maxBlankLines = null: XAML Styler also changes the whitespace in text and comments.", result.Output, StringComparison.Ordinal);
        Assert.True(result.Output.IndexOf("(element layout)", StringComparison.Ordinal) < result.Output.IndexOf("Unknown = 1", StringComparison.Ordinal));
        Assert.Contains("\"attributeGroups\": [", result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(temp.Combine(ConfigurationKeys.FileName)));
    }

    [Fact]
    public async Task JsonReportMatchesSchema()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, Settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        SchemaValidator.AssertValid(SchemaValidator.ConfigMigrate, result.Output);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(SettingsFileName, root.GetProperty("source").GetString());
        Assert.Equal(4, root.GetProperty("configuration").GetProperty("attributeGroups").GetArrayLength());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "ReorderVSM");
        Assert.Equal("unsupported", item.GetProperty("status").GetString());
        Assert.Equal(14, item.GetProperty("line").GetInt32());
    }

    [Theory]
    [InlineData("null", "\"Mixed\"", "ignored")]
    [InlineData("true", "\"Spaces\"", "converted")]
    [InlineData("true", "1", "converted")]
    [InlineData("true", "\"Mixed\"", "approximate")]
    public async Task AttributeIndentationStyleDependsOnTabs(string tabs, string style, string status)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"IndentWithTabs\": {tabs}, \"AttributeIndentationStyle\": {style} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var item = document.RootElement.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "AttributeIndentationStyle");
        Assert.Equal(status, item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("true", "whitespace")]
    [InlineData("false", "none")]
    public async Task EmptyElementsAreConverted(string remove, string expected)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"RemoveEndingTagOfEmptyElement\": {remove} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(expected, root.GetProperty("configuration").GetProperty("collapseEmptyElements").GetString());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "RemoveEndingTagOfEmptyElement");
        Assert.Equal("converted", item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task MissingKeysUseXamlStylerDefaults()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var configuration = document.RootElement.GetProperty("configuration");
        Assert.Equal(2, configuration.GetProperty(ConfigurationKeys.MaxAttributesOnOneLine).GetInt32());
        Assert.False(configuration.GetProperty(ConfigurationKeys.FirstAttributeOnSameLine).GetBoolean());
        Assert.Equal(10, configuration.GetProperty(ConfigurationKeys.NoWrapElements).GetArrayLength());
        Assert.Equal(11, configuration.GetProperty(ConfigurationKeys.AttributeGroups).GetArrayLength());
        Assert.True(configuration.GetProperty(ConfigurationKeys.SortAttributes).GetBoolean());
        Assert.False(configuration.TryGetProperty(ConfigurationKeys.IndentSize, out _));
        var item = document.RootElement.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "ReorderVSM");
        Assert.Equal("Last", item.GetProperty("value").GetString());
        Assert.Equal(JsonValueKind.Null, item.GetProperty("line").ValueKind);
    }

    [Fact]
    public async Task ExistingOutputIsNotOverwritten()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, Settings);
        var output = temp.Write(ConfigurationKeys.FileName, "{}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--output", ConfigurationKeys.FileName);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("XAMLFORMAT302", result.Output, StringComparison.Ordinal);
        Assert.Equal("{}", await File.ReadAllTextAsync(output, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("{\n  \"IndentSize\": 4,\n  \"indentsize\": 2\n}", 3, "Duplicate key")]
    [InlineData("{\n  \"IndentSize\": \"4\"\n}", 2, "Invalid value")]
    [InlineData("{\n  \"ReorderVSM\": 3\n}", 2, "Invalid value")]
    [InlineData("{\n  \"ReorderVSM\": \"Top\"\n}", 2, "Invalid value")]
    [InlineData("{\n  \"AttributeOrderingRuleGroups\": [ 1 ]\n}", 2, "Invalid value")]
    [InlineData("{\n  'IndentSize': 4\n}", 2, "not valid JSON")]
    [InlineData("[]", 1, "JSON object")]
    public async Task InvalidSettingsAreErrors(string settings, int line, string message)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--output", ConfigurationKeys.FileName);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"{SettingsFileName}({line}): error XAMLFORMAT200: ", result.Output, StringComparison.Ordinal);
        Assert.Contains(message, result.Output, StringComparison.Ordinal);
        Assert.False(File.Exists(temp.Combine(ConfigurationKeys.FileName)));
    }

    [Fact]
    public async Task LineNumbersAfterLineBreaksInStrings()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{\n  \"FirstLineAttributes\": \"a,\n    b\",\n  \"IndentSize\": true\n}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"{SettingsFileName}(4): error XAMLFORMAT200: Invalid value for 'IndentSize'.", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MissingFileIsError()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(2, result.ExitCode);
        SchemaValidator.AssertValid(SchemaValidator.ConfigMigrate, result.Output);
        Assert.Contains("XAMLFORMAT300", result.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DiffFormatIsRejected()
    {
        using var temp = new TempDirectory();

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "diff");

        Assert.Equal(2, result.ExitCode);
        Assert.Contains("XAMLFORMAT400", result.Error, StringComparison.Ordinal);
    }
}

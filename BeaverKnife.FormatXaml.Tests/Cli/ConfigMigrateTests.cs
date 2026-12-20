namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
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
        Assert.False(options.SeparateCatchAllAttributes);
        Assert.True(options.FirstAttributeOnSameLine);
        Assert.True(options.FillFirstLine);
        Assert.Equal(["Setter", "GradientStop"], options.NoWrapElements);
        Assert.True(options.SeparateMarkupExtensions);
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
        Assert.Contains("converted   MaxAttributesPerLine = 1 (default) -> maxAttributesPerLine = 1, separateCatchAllAttributes = false", result.Output, StringComparison.Ordinal);
        Assert.Contains("converted   NewlineExemptionElements = \"Setter, GradientStop\" (line 5) -> noWrapElements = [2 items]: Line breaks in the string were accepted.", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate AttributeOrderingRuleGroups = [4 items] (line 8)", result.Output, StringComparison.Ordinal);
        Assert.Contains("unsupported ReorderVSM = First (line 14)", result.Output, StringComparison.Ordinal);
        Assert.Contains("ignored     ThicknessSeparator = None (line 15)", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate FormatMarkupExtension = true (default) -> separateMarkupExtensions = true: Markup extension values are not formatted.", result.Output, StringComparison.Ordinal);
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

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task MarkupExtensionLayoutIsConverted(string format, bool expected)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"FormatMarkupExtension\": {format} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(expected, root.GetProperty("configuration").GetProperty(ConfigurationKeys.SeparateMarkupExtensions).GetBoolean());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "FormatMarkupExtension");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("{ \"CommentPadding\": 1 }", 1)]
    [InlineData("{ \"CommentPadding\": -1 }", 0)]
    [InlineData("{}", 2)]
    public async Task CommentPaddingIsConverted(string settings, int expected)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(expected, root.GetProperty("configuration").GetProperty(ConfigurationKeys.CommentPadding).GetInt32());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "CommentPadding");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("{}", "default", "converted")]
    [InlineData("{ \"RootElementLineBreakRule\": \"Always\" }", "always", "converted")]
    [InlineData("{ \"RootElementLineBreakRule\": 1, \"MaxAttributesPerLine\": 0 }", "always", "approximate")]
    [InlineData("{ \"RootElementLineBreakRule\": 2 }", "never", "converted")]
    public async Task RootElementLineBreakRuleIsConverted(string settings, string expected, string status)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(expected, root.GetProperty("configuration").GetProperty(ConfigurationKeys.RootElementWrap).GetString());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "RootElementLineBreakRule");
        Assert.Equal(status, item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task FirstLineAttributesAreConverted()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{ \"FirstLineAttributes\": \"x:Name, x:Key, Grid.*, a b\" }");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(["x:Key", "x:Name"], root.GetProperty("configuration").GetProperty(ConfigurationKeys.FirstLineAttributes).EnumerateArray().Select(static x => x.GetString()));
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "FirstLineAttributes");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
        Assert.EndsWith("Invalid names were skipped: Grid.*, a b.", item.GetProperty("message").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"x:Name\", \"EnableAttributeReordering\": false")]
    public async Task FirstLineAttributesAreIgnored(string value)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"FirstLineAttributes\": {value} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.False(root.GetProperty("configuration").TryGetProperty(ConfigurationKeys.FirstLineAttributes, out _));
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "FirstLineAttributes");
        Assert.Equal("ignored", item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("true", "align")]
    [InlineData("false", "indent")]
    public async Task AttributeIndentationDependsOnFirstAttribute(string keepFirst, string expected)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"KeepFirstAttributeOnSameLine\": {keepFirst}, \"AttributeIndentation\": 0 }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        Assert.Equal(expected, document.RootElement.GetProperty("configuration").GetProperty(ConfigurationKeys.AttributeIndent).GetString());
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
    public async Task DiagnosticsAreOrderedByLine()
    {
        using var temp = new TempDirectory();
        var groups = String.Join(", ", Enumerable.Range(0, 1025).Select(static x => $"\"a{x}\""));
        temp.Write(SettingsFileName, $"{{\n  \"AttributeOrderingRuleGroups\": [ {groups} ],\n  \"IndentSize\": \"4\"\n}}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(2, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var diagnostics = document.RootElement.GetProperty("diagnostics").EnumerateArray().ToList();
        Assert.Equal([DiagnosticCodes.LimitExceeded, DiagnosticCodes.InvalidConfiguration], diagnostics.Select(static x => x.GetProperty("code").GetString()));
        Assert.Equal([2, 3], diagnostics.Select(static x => x.GetProperty("location").GetProperty("line").GetInt32()));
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

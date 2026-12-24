namespace BeaverKnife.FormatXaml.Core.Cli;

using System.Text;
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
        Assert.True(options.FormatMarkupExtensions);
        Assert.Equal(MarkupExtensionWrap.Always, options.WrapMarkupExtensions);
        Assert.Equal(["Binding"], options.NoWrapMarkupExtensions);
        Assert.Empty(options.ThicknessAttributes);
        Assert.True(options.SeparateAttributeGroups);
        Assert.Equal(["xmlns, xmlns:*", "x:Name, Name", "*", "*:*"], options.AttributeGroups);
        Assert.True(options.SortAttributes);
        Assert.True(options.SortAttributesByName);
        Assert.Null(options.MaxLineLength);
        Assert.True(options.IndentElements);
        Assert.True(options.BreakElements);
        Assert.Null(options.MaxBlankLines);
        Assert.Equal(CollapseEmptyElements.Whitespace, options.CollapseEmptyElements);
        Assert.False(options.SortGridChildren);
        Assert.False(options.SortSetters);
        Assert.True(options.VisualStatesBeforeContent);
        Assert.True(options.IndentComments);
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
        Assert.Contains("approximate ReorderVSM = First (line 14) -> visualStatesBeforeContent = true: Visual states are put after all property elements before the content, and the other elements are not moved.", result.Output, StringComparison.Ordinal);
        Assert.Contains("converted   ReorderGridChildren = false (default) -> sortGridChildren = false", result.Output, StringComparison.Ordinal);
        Assert.Contains("ignored     ThicknessSeparator = None (line 15)", result.Output, StringComparison.Ordinal);
        Assert.Contains("ignored     ThicknessAttributes = \"Margin, Padding, BorderThickness, ThumbnailClipMargin\" (default): Only converted with ThicknessSeparator Comma.", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate FormatMarkupExtension = true (default) -> formatMarkupExtensions = true, wrapMarkupExtensions = \"always\", separateMarkupExtensions = true: Values that cannot be parsed are not changed. x:Bind values and x: attributes are kept on one line.", result.Output, StringComparison.Ordinal);
        Assert.Contains("converted   NoNewLineMarkupExtensions = \"x:Bind, Binding\" (default) -> noWrapMarkupExtensions = [1 items]", result.Output, StringComparison.Ordinal);
        Assert.Contains("unknown     Unknown = 1 (line 17)", result.Output, StringComparison.Ordinal);
        Assert.Contains("approximate (element layout) = always (default) -> indentElements = true, breakElements = true, maxBlankLines = null, indentComments = true: XAML Styler also changes the whitespace in text and aligns the lines of multi-line comments.", result.Output, StringComparison.Ordinal);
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
        Assert.Equal("approximate", item.GetProperty("status").GetString());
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
    [InlineData("true", "always", true)]
    [InlineData("false", "none", false)]
    public async Task MarkupExtensionLayoutIsConverted(string format, string wrap, bool separate)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"FormatMarkupExtension\": {format} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        var configuration = root.GetProperty("configuration");
        Assert.True(configuration.GetProperty(ConfigurationKeys.FormatMarkupExtensions).GetBoolean());
        Assert.Equal(wrap, configuration.GetProperty(ConfigurationKeys.WrapMarkupExtensions).GetString());
        Assert.Equal(separate, configuration.GetProperty(ConfigurationKeys.SeparateMarkupExtensions).GetBoolean());
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "FormatMarkupExtension");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
    }

    [Fact]
    public async Task NoNewLineMarkupExtensionsAreConverted()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{ \"NoNewLineMarkupExtensions\": \"x:Bind, Binding, StaticResource, Binding, a b\" }");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(["Binding", "StaticResource"], root.GetProperty("configuration").GetProperty(ConfigurationKeys.NoWrapMarkupExtensions).EnumerateArray().Select(static x => x.GetString()));
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "NoNewLineMarkupExtensions");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
        Assert.Equal("Invalid names were skipped: a b.", item.GetProperty("message").GetString());
    }

    [Fact]
    public async Task NoNewLineMarkupExtensionsAreIgnoredWithoutFormatting()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{ \"FormatMarkupExtension\": false, \"NoNewLineMarkupExtensions\": \"Binding\" }");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.False(root.GetProperty("configuration").TryGetProperty(ConfigurationKeys.NoWrapMarkupExtensions, out _));
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "NoNewLineMarkupExtensions");
        Assert.Equal("ignored", item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("\"None\"", "ignored", false)]
    [InlineData("\"Space\"", "unsupported", false)]
    [InlineData("\"Comma\"", "approximate", true)]
    public async Task ThicknessSeparatorIsConverted(string separator, string status, bool converted)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"ThicknessSeparator\": {separator} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        SchemaValidator.AssertValid(SchemaValidator.ConfigMigrate, result.Output);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(converted, root.GetProperty("configuration").TryGetProperty(ConfigurationKeys.ThicknessAttributes, out _));
        var items = root.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(status, items.Single(static x => x.GetProperty("key").GetString() == "ThicknessSeparator").GetProperty("status").GetString());
        Assert.Equal(converted ? "converted" : "ignored", items.Single(static x => x.GetProperty("key").GetString() == "ThicknessAttributes").GetProperty("status").GetString());
    }

    [Fact]
    public async Task ThicknessAttributesAreConverted()
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, "{ \"ThicknessAttributes\": \"Margin, Padding, Margin, *Thickness, a b\" }");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(["Margin", "Padding", "*Thickness"], root.GetProperty("configuration").GetProperty(ConfigurationKeys.ThicknessAttributes).EnumerateArray().Select(static x => x.GetString()));
        var item = root.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "ThicknessAttributes");
        Assert.Equal("approximate", item.GetProperty("status").GetString());
        Assert.Equal("Invalid patterns were skipped: a b. XAML Styler also matches prefixed names with: *Thickness.", item.GetProperty("message").GetString());
    }

    [Theory]
    [InlineData("{ \"ReorderVSM\": \"None\" }", "ReorderVSM", "converted", ConfigurationKeys.VisualStatesBeforeContent, false)]
    [InlineData("{ \"ReorderVSM\": 1 }", "ReorderVSM", "approximate", ConfigurationKeys.VisualStatesBeforeContent, true)]
    [InlineData("{ \"ReorderVSM\": \"Last\" }", "ReorderVSM", "unsupported", ConfigurationKeys.VisualStatesBeforeContent, null)]
    [InlineData("{}", "ReorderVSM", "unsupported", ConfigurationKeys.VisualStatesBeforeContent, null)]
    [InlineData("{ \"ReorderGridChildren\": true }", "ReorderGridChildren", "approximate", ConfigurationKeys.SortGridChildren, true)]
    [InlineData("{}", "ReorderGridChildren", "converted", ConfigurationKeys.SortGridChildren, false)]
    [InlineData("{ \"ReorderSetters\": \"None\" }", "ReorderSetters", "converted", ConfigurationKeys.SortSetters, false)]
    [InlineData("{ \"ReorderSetters\": \"Property\" }", "ReorderSetters", "approximate", ConfigurationKeys.SortSetters, true)]
    [InlineData("{ \"ReorderSetters\": 2 }", "ReorderSetters", "approximate", ConfigurationKeys.SortSetters, true)]
    [InlineData("{ \"ReorderSetters\": \"TargetNameThenProperty\" }", "ReorderSetters", "approximate", ConfigurationKeys.SortSetters, true)]
    [InlineData("{ \"ReorderSetters\": \"Property\", \"AttributeOrderingRuleGroups\": [] }", "ReorderSetters", "approximate", ConfigurationKeys.SortSetters, false)]
    [InlineData("{ \"ReorderSetters\": \"None\", \"AttributeOrderingRuleGroups\": [] }", "ReorderSetters", "converted", ConfigurationKeys.SortSetters, false)]
    public async Task ChildElementOrderIsConverted(string settings, string name, string status, string key, bool? expected)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, settings);

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        SchemaValidator.AssertValid(SchemaValidator.ConfigMigrate, result.Output);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        Assert.Equal(expected, root.GetProperty("configuration").TryGetProperty(key, out var value) ? value.GetBoolean() : null);
        var item = root.GetProperty("items").EnumerateArray().Single(x => x.GetProperty("key").GetString() == name);
        Assert.Equal(status, item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("true", "unsupported")]
    [InlineData("false", "ignored")]
    public async Task CanvasChildrenAreNotSorted(string value, string status)
    {
        using var temp = new TempDirectory();
        temp.Write(SettingsFileName, $"{{ \"ReorderCanvasChildren\": {value} }}");

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName, "--format", "json");

        Assert.Equal(0, result.ExitCode);
        using var document = JsonDocument.Parse(result.Output);
        var item = document.RootElement.GetProperty("items").EnumerateArray().Single(static x => x.GetProperty("key").GetString() == "ReorderCanvasChildren");
        Assert.Equal(status, item.GetProperty("status").GetString());
    }

    [Theory]
    [InlineData("{ \"CommentPadding\": 1 }", 1)]
    [InlineData("{ \"CommentPadding\": -1 }", 0)]
    [InlineData("{ \"CommentPadding\": 101 }", 100)]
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
        SchemaValidator.AssertValid(SchemaValidator.ConfigMigrate, result.Output);
        using var document = JsonDocument.Parse(result.Output);
        var configuration = document.RootElement.GetProperty("configuration");
        Assert.Equal(2, configuration.GetProperty(ConfigurationKeys.MaxAttributesOnOneLine).GetInt32());
        Assert.False(configuration.GetProperty(ConfigurationKeys.FirstAttributeOnSameLine).GetBoolean());
        Assert.Equal(10, configuration.GetProperty(ConfigurationKeys.NoWrapElements).GetArrayLength());
        Assert.Equal(11, configuration.GetProperty(ConfigurationKeys.AttributeGroups).GetArrayLength());
        Assert.True(configuration.GetProperty(ConfigurationKeys.SortAttributes).GetBoolean());
        Assert.True(configuration.GetProperty(ConfigurationKeys.FormatMarkupExtensions).GetBoolean());
        Assert.Equal("always", configuration.GetProperty(ConfigurationKeys.WrapMarkupExtensions).GetString());
        Assert.Equal(["Binding"], configuration.GetProperty(ConfigurationKeys.NoWrapMarkupExtensions).EnumerateArray().Select(static x => x.GetString()));
        Assert.Equal(["Margin", "Padding", "BorderThickness", "ThumbnailClipMargin"], configuration.GetProperty(ConfigurationKeys.ThicknessAttributes).EnumerateArray().Select(static x => x.GetString()));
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
    [InlineData("{\n  \"FirstLineAttributes\": \"\\ud800\"\n}", 2, "Invalid value")]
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

    [Theory]
    [InlineData("{ \"FirstLineAttributes\": \"\u00e9\" }", "The file is not UTF-8.")]
    [InlineData("{ \"Unknown\": \"\u00e9\" }", "The file is not UTF-8.")]
    [InlineData("{ \"\\ud800\": 1 }", "The file is not valid JSON.")]
    public async Task InvalidTextIsError(string settings, string message)
    {
        using var temp = new TempDirectory();
        temp.WriteBytes(SettingsFileName, Encoding.Latin1.GetBytes(settings));

        var result = await CliRunner.RunAsync(temp.Path, "config", "migrate", SettingsFileName);

        Assert.Equal(2, result.ExitCode);
        Assert.Contains($"{SettingsFileName}: error XAMLFORMAT200: {message}", result.Output, StringComparison.Ordinal);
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

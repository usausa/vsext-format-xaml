namespace BeaverKnife.FormatXaml.Core.Configuration;

using System.Text;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;

public sealed class OptionsResolverTests
{
    [Fact]
    public void DefaultsAreUsedWithoutSettings()
    {
        using var temp = new TempDirectory();

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default, result.Options);
        Assert.Null(result.ConfigurationPath);
        Assert.False(result.IsExcluded);
        Assert.All(result.Values, static x => Assert.Equal(OptionOrigin.Default, x.Origin));
        Assert.Equal(ConfigurationKeys.All.Append(ConfigurationKeys.Exclude), result.Values.Select(static x => x.Key));
    }

    [Fact]
    public void AllKeysAreApplied()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """
            {
              "$schema": "https://example.com/format-xaml.schema.json",
              "indentStyle": "tab",
              "indentSize": 2,
              "tabWidth": 8,
              "wrapMode": "none",
              "maxAttributesOnOneLine": 0,
              "maxAttributesPerLine": null,
              "firstAttributeOnSameLine": false,
              "attributeIndent": "indent",
              "exclude": []
            }
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainView.axaml"));

        Assert.Empty(result.Diagnostics);
        var expected = new FormatterOptions
        {
            WrapMode = WrapMode.None,
            MaxAttributesOnOneLine = 0,
            MaxAttributesPerLine = null,
            FirstAttributeOnSameLine = false,
            AttributeIndent = AttributeIndent.Indent,
            IndentStyle = IndentStyle.Tab,
            IndentSize = 2,
            TabWidth = 8
        };
        Assert.Equal(expected, result.Options);
    }

    [Fact]
    public void AttributeLayoutKeysAreApplied()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """
            {
              "firstLineAttributes": [ "x:Name", "Grid.*" ],
              "noWrapElements": [ "Setter", "clam:CategoryAxis" ],
              "separateMarkupExtensions": true,
              "separateAttributeGroups": true,
              "separateCatchAllAttributes": false,
              "attributeGroups": [ "xmlns, xmlns:*", "Grid.*", "*", "*:*" ],
              "maxLineLength": 120,
              "wrapLongElements": true,
              "closingBracketOnNewLine": true,
              "spaceBeforeClosingSlash": false,
              "collapseEmptyElements": "whitespace"
            }
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        var options = Assert.IsType<FormatterOptions>(result.Options);
        Assert.Equal(["x:Name", "Grid.*"], options.FirstLineAttributes);
        Assert.Equal(["Setter", "clam:CategoryAxis"], options.NoWrapElements);
        Assert.True(options.SeparateMarkupExtensions);
        Assert.True(options.SeparateAttributeGroups);
        Assert.False(options.SeparateCatchAllAttributes);
        Assert.Equal(["xmlns, xmlns:*", "Grid.*", "*", "*:*"], options.AttributeGroups);
        Assert.Equal(120, options.MaxLineLength);
        Assert.True(options.WrapLongElements);
        Assert.True(options.ClosingBracketOnNewLine);
        Assert.False(options.SpaceBeforeClosingSlash);
        Assert.Equal(CollapseEmptyElements.Whitespace, options.CollapseEmptyElements);
        var groups = Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.AttributeGroups);
        Assert.Equal("[\"xmlns, xmlns:*\", \"Grid.*\", \"*\", \"*:*\"]", groups.Value);
    }

    [Fact]
    public void SortKeysAreApplied()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """
            {
              "fillFirstLine": true,
              "attributeGroups": [ "x:Name", "*" ],
              "sortAttributes": true,
              "sortAttributesByName": true,
              "sortGridChildren": true,
              "sortSetters": true,
              "visualStatesBeforeContent": true
            }
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        var options = Assert.IsType<FormatterOptions>(result.Options);
        Assert.True(options.FillFirstLine);
        Assert.True(options.SortAttributes);
        Assert.True(options.SortAttributesByName);
        Assert.True(options.SortGridChildren);
        Assert.True(options.SortSetters);
        Assert.True(options.VisualStatesBeforeContent);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("null", null)]
    public void ElementLayoutKeysAreApplied(string maxBlankLines, int? expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""
            {
              "indentElements": false,
              "breakElements": false,
              "inlineElements": [ "TextBlock", "local:Label" ],
              "maxBlankLines": {{maxBlankLines}}
            }
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        var options = Assert.IsType<FormatterOptions>(result.Options);
        Assert.False(options.IndentElements);
        Assert.False(options.BreakElements);
        Assert.Equal(["TextBlock", "local:Label"], options.InlineElements);
        Assert.Equal(expected, options.MaxBlankLines);
    }

    [Theory]
    [InlineData("none", TrimBlankLines.None)]
    [InlineData("nested", TrimBlankLines.Nested)]
    [InlineData("all", TrimBlankLines.All)]
    public void TrimBlankLinesIsApplied(string value, TrimBlankLines expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "trimBlankLines": "{{value}}" }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(expected, Assert.IsType<FormatterOptions>(result.Options).TrimBlankLines);
        Assert.Equal(value, Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.TrimBlankLines).Value);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("2", 2)]
    [InlineData("null", null)]
    public void CommentPaddingIsApplied(string value, int? expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "commentPadding": {{value}} }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default with { CommentPadding = expected }, result.Options);
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void IndentCommentsIsApplied(string value, bool expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "indentComments": {{value}} }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default with { IndentComments = expected }, result.Options);
    }

    [Theory]
    [InlineData("default", RootElementWrap.Default)]
    [InlineData("always", RootElementWrap.Always)]
    [InlineData("never", RootElementWrap.Never)]
    public void RootElementWrapIsApplied(string value, RootElementWrap expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "rootElementWrap": "{{value}}" }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default with { RootElementWrap = expected }, result.Options);
    }

    [Theory]
    [InlineData("\"lf\"", "\"utf-8\"", "true", EndOfLine.Lf, FileEncoding.Utf8, true)]
    [InlineData("\"crlf\"", "\"utf-8-bom\"", "false", EndOfLine.CrLf, FileEncoding.Utf8Bom, false)]
    [InlineData("null", "\"utf-16le\"", "null", null, FileEncoding.Utf16Le, null)]
    [InlineData("null", "\"utf-16be\"", "null", null, FileEncoding.Utf16Be, null)]
    [InlineData("null", "null", "null", null, null, null)]
    public void FileKeysAreApplied(string endOfLine, string encoding, string insertFinalNewline, EndOfLine? expectedEndOfLine, FileEncoding? expectedEncoding, bool? expectedInsertFinalNewline)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""{ "endOfLine": {{endOfLine}}, "encoding": {{encoding}}, "insertFinalNewline": {{insertFinalNewline}} }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default with { EndOfLine = expectedEndOfLine, Encoding = expectedEncoding, InsertFinalNewline = expectedInsertFinalNewline }, result.Options);
    }

    [Fact]
    public void FileKeysDefaultToNull()
    {
        using var temp = new TempDirectory();

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal("null", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.EndOfLine).Value);
        Assert.Equal("null", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.Encoding).Value);
        Assert.Equal("null", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.InsertFinalNewline).Value);
    }

    [Fact]
    public void InlineElementsDefaultIsShown()
    {
        using var temp = new TempDirectory();

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        var value = Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.InlineElements);
        Assert.StartsWith("[\"TextBlock\", \"RichTextBlock\",", value.Value, StringComparison.Ordinal);
        Assert.Equal("1", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.MaxBlankLines).Value);
    }

    [Theory]
    [InlineData("none", MarkupExtensionWrap.None)]
    [InlineData("long", MarkupExtensionWrap.LongLines)]
    [InlineData("always", MarkupExtensionWrap.Always)]
    public void AttributeValueKeysAreApplied(string wrap, MarkupExtensionWrap expected)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, $$"""
            {
              "maxLineLength": 120,
              "formatMarkupExtensions": true,
              "wrapMarkupExtensions": "{{wrap}}",
              "noWrapMarkupExtensions": [ "Binding", "x:Bind", "local:Text" ],
              "thicknessAttributes": [ "Margin", "*Padding" ]
            }
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        var options = Assert.IsType<FormatterOptions>(result.Options);
        Assert.True(options.FormatMarkupExtensions);
        Assert.Equal(expected, options.WrapMarkupExtensions);
        Assert.Equal(["Binding", "x:Bind", "local:Text"], options.NoWrapMarkupExtensions);
        Assert.Equal(["Margin", "*Padding"], options.ThicknessAttributes);
    }

    [Fact]
    public void AttributeValueDefaultsAreShown()
    {
        using var temp = new TempDirectory();

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal("false", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.FormatMarkupExtensions).Value);
        Assert.Equal("none", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.WrapMarkupExtensions).Value);
        var noWrap = Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.NoWrapMarkupExtensions);
        Assert.Equal("[\"Binding\"]", noWrap.Value);
        Assert.Equal(["Binding"], noWrap.Items);
        Assert.Equal("[]", Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.ThicknessAttributes).Value);
    }

    [Theory]
    [InlineData("always", "")]
    [InlineData("long", ",\n  \"maxLineLength\": 120")]
    public void FormatMarkupExtensionsIsRequired(string wrap, string maxLineLength)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, $"{{\n  \"wrapMarkupExtensions\": \"{wrap}\"{maxLineLength}\n}}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, 2, null), diagnostic.Location);
        Assert.Equal($"'formatMarkupExtensions' must be true when 'wrapMarkupExtensions' is '{wrap}'.", diagnostic.Message);
    }

    [Fact]
    public void MaxLineLengthIsRequiredForLongWrap()
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, "{\n  \"formatMarkupExtensions\": true,\n  \"wrapMarkupExtensions\": \"long\"\n}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, 3, null), diagnostic.Location);
        Assert.Equal("'maxLineLength' is required when 'wrapMarkupExtensions' is 'long'.", diagnostic.Message);
    }

    [Theory]
    [InlineData("\"wrapLongElements\": true,\n  \"maxLineLength\": \"120\"", "Invalid value '120' for 'maxLineLength'.")]
    [InlineData("\"sortAttributes\": true,\n  \"attributeGroups\": \"Name\"", "Invalid value 'Name' for 'attributeGroups'.")]
    [InlineData("\"sortAttributes\": true,\n  \"attributeGroups\": [ \"a b\" ]", "Invalid value 'a b' for 'attributeGroups'.")]
    [InlineData("\"sortSetters\": true,\n  \"attributeGroups\": \"Name\"", "Invalid value 'Name' for 'attributeGroups'.")]
    [InlineData("\"wrapMarkupExtensions\": \"always\",\n  \"formatMarkupExtensions\": \"true\"", "Invalid value 'true' for 'formatMarkupExtensions'.")]
    public void InvalidRequiredValueIsReportedOnce(string settings, string message)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, $"{{\n  {settings}\n}}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(new DiagnosticLocation(config, 3, null), diagnostic.Location);
        Assert.Equal(message, diagnostic.Message);
    }

    [Theory]
    [InlineData(ConfigurationKeys.SortAttributes)]
    [InlineData(ConfigurationKeys.SortSetters)]
    public void AttributeGroupsAreRequired(string key)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, $"{{\n  \"{key}\": true,\n  \"attributeGroups\": []\n}}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, 2, null), diagnostic.Location);
        Assert.Contains(ConfigurationKeys.AttributeGroups, diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData(",\n  \"maxLineLength\": null")]
    public void MaxLineLengthIsRequired(string maxLineLength)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, $"{{\n  \"wrapLongElements\": true{maxLineLength}\n}}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, 2, null), diagnostic.Location);
        Assert.Contains(ConfigurationKeys.MaxLineLength, diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ConfigurationKeys.NoWrapElements, 1025, 1)]
    [InlineData(ConfigurationKeys.InlineElements, 1025, 1)]
    [InlineData(ConfigurationKeys.AttributeGroups, 1025, 1)]
    [InlineData(ConfigurationKeys.AttributeGroups, 1, 4097)]
    [InlineData(ConfigurationKeys.FirstLineAttributes, 1025, 1)]
    [InlineData(ConfigurationKeys.NoWrapMarkupExtensions, 1025, 1)]
    [InlineData(ConfigurationKeys.ThicknessAttributes, 1025, 1)]
    public void ListLimitsAreChecked(string key, int items, int patterns)
    {
        using var temp = new TempDirectory();
        var item = "\"" + String.Join(",", Enumerable.Range(0, patterns).Select(static x => $"a{x}")) + "\"";
        temp.Write(ConfigurationKeys.FileName, $"{{ \"{key}\": [ {String.Join(", ", Enumerable.Repeat(item, items))} ] }}");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, Assert.Single(result.Diagnostics).Code);
    }

    [Fact]
    public void NearestFileIsUsedWithoutMerging()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "wrapMode": "none", "indentSize": 2 }""");
        var nearest = temp.Write("src/Views/" + ConfigurationKeys.FileName, """{ "maxBlankLines": 2 }""");

        var result = OptionsResolver.Resolve(temp.Combine("src/Views/Pages/MainPage.xaml"));

        Assert.Equal(Path.GetFullPath(nearest), result.ConfigurationPath);
        Assert.Equal(FormatterOptions.Default with { MaxBlankLines = 2 }, result.Options);
    }

    [Fact]
    public void TabWidthDefaultsToIndentSize()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "indentSize": 3 }""");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal(3, result.Options?.TabWidth);
        var tabWidth = Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.TabWidth);
        Assert.Equal("3", tabWidth.Value);
        Assert.Equal(OptionOrigin.Default, tabWidth.Origin);
    }

    [Fact]
    public void CommentsAndTrailingCommasAreAllowed()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, "﻿{\n  // comment\n  \"indentSize\": 2,\n}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(2, result.Options?.IndentSize);
    }

    [Fact]
    public void OriginIsReported()
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, "{\n  \"indentSize\": 2,\n  \"wrapMode\": \"none\"\n}\n");

        var result = OptionsResolver.Resolve(temp.Combine("Views/MainPage.xaml"));

        var wrapMode = Assert.Single(result.Values, static x => x.Key == ConfigurationKeys.WrapMode);
        Assert.Equal(new ResolvedValue(ConfigurationKeys.WrapMode, "none", OptionOrigin.File, config, 3), wrapMode);
    }

    [Theory]
    [InlineData(ConfigurationKeys.IndentStyle, "\"spaces\"")]
    [InlineData(ConfigurationKeys.IndentStyle, "\"Space\"")]
    [InlineData(ConfigurationKeys.IndentSize, "0")]
    [InlineData(ConfigurationKeys.IndentSize, "\"2\"")]
    [InlineData(ConfigurationKeys.IndentSize, "101")]
    [InlineData(ConfigurationKeys.TabWidth, "-1")]
    [InlineData(ConfigurationKeys.TabWidth, "101")]
    [InlineData(ConfigurationKeys.WrapMode, "\"groups\"")]
    [InlineData(ConfigurationKeys.MaxAttributesOnOneLine, "-1")]
    [InlineData(ConfigurationKeys.MaxAttributesOnOneLine, "2147483648")]
    [InlineData(ConfigurationKeys.MaxAttributesOnOneLine, "null")]
    [InlineData(ConfigurationKeys.MaxAttributesPerLine, "0")]
    [InlineData(ConfigurationKeys.MaxAttributesPerLine, "1.5")]
    [InlineData(ConfigurationKeys.FirstAttributeOnSameLine, "\"true\"")]
    [InlineData(ConfigurationKeys.AttributeIndent, "\"column\"")]
    [InlineData(ConfigurationKeys.NoWrapElements, "\"Setter\"")]
    [InlineData(ConfigurationKeys.NoWrapElements, "[1]")]
    [InlineData(ConfigurationKeys.NoWrapElements, "[\"\"]")]
    [InlineData(ConfigurationKeys.NoWrapElements, "[\"a b\"]")]
    [InlineData(ConfigurationKeys.NoWrapElements, "[\"a:b:c\"]")]
    [InlineData(ConfigurationKeys.RootElementWrap, "\"Always\"")]
    [InlineData(ConfigurationKeys.RootElementWrap, "null")]
    [InlineData(ConfigurationKeys.SeparateMarkupExtensions, "\"true\"")]
    [InlineData(ConfigurationKeys.SeparateAttributeGroups, "\"true\"")]
    [InlineData(ConfigurationKeys.SeparateCatchAllAttributes, "1")]
    [InlineData(ConfigurationKeys.AttributeGroups, "\"*\"")]
    [InlineData(ConfigurationKeys.AttributeGroups, "[\"a,,b\"]")]
    [InlineData(ConfigurationKeys.AttributeGroups, "[\" \"]")]
    [InlineData(ConfigurationKeys.MaxLineLength, "0")]
    [InlineData(ConfigurationKeys.MaxLineLength, "1.5")]
    [InlineData(ConfigurationKeys.WrapLongElements, "\"true\"")]
    [InlineData(ConfigurationKeys.ClosingBracketOnNewLine, "1")]
    [InlineData(ConfigurationKeys.SpaceBeforeClosingSlash, "null")]
    [InlineData(ConfigurationKeys.CollapseEmptyElements, "\"all\"")]
    [InlineData(ConfigurationKeys.CollapseEmptyElements, "true")]
    [InlineData(ConfigurationKeys.CommentPadding, "-1")]
    [InlineData(ConfigurationKeys.CommentPadding, "101")]
    [InlineData(ConfigurationKeys.CommentPadding, "1.5")]
    [InlineData(ConfigurationKeys.CommentPadding, "\"1\"")]
    [InlineData(ConfigurationKeys.IndentComments, "\"true\"")]
    [InlineData(ConfigurationKeys.IndentComments, "null")]
    [InlineData(ConfigurationKeys.FillFirstLine, "1")]
    [InlineData(ConfigurationKeys.FirstLineAttributes, "\"x:Name\"")]
    [InlineData(ConfigurationKeys.FirstLineAttributes, "[1]")]
    [InlineData(ConfigurationKeys.FirstLineAttributes, "[\"a, b\"]")]
    [InlineData(ConfigurationKeys.FirstLineAttributes, "[\"a b\"]")]
    [InlineData(ConfigurationKeys.SortAttributes, "\"true\"")]
    [InlineData(ConfigurationKeys.SortAttributesByName, "null")]
    [InlineData(ConfigurationKeys.FormatMarkupExtensions, "\"true\"")]
    [InlineData(ConfigurationKeys.WrapMarkupExtensions, "\"Always\"")]
    [InlineData(ConfigurationKeys.WrapMarkupExtensions, "null")]
    [InlineData(ConfigurationKeys.NoWrapMarkupExtensions, "\"Binding\"")]
    [InlineData(ConfigurationKeys.NoWrapMarkupExtensions, "[\"a b\"]")]
    [InlineData(ConfigurationKeys.ThicknessAttributes, "\"Margin\"")]
    [InlineData(ConfigurationKeys.ThicknessAttributes, "[\"Margin, Padding\"]")]
    [InlineData(ConfigurationKeys.IndentElements, "\"true\"")]
    [InlineData(ConfigurationKeys.BreakElements, "1")]
    [InlineData(ConfigurationKeys.InlineElements, "\"Run\"")]
    [InlineData(ConfigurationKeys.InlineElements, "[\"a b\"]")]
    [InlineData(ConfigurationKeys.MaxBlankLines, "-1")]
    [InlineData(ConfigurationKeys.MaxBlankLines, "1.5")]
    [InlineData(ConfigurationKeys.TrimBlankLines, "\"root\"")]
    [InlineData(ConfigurationKeys.TrimBlankLines, "true")]
    [InlineData(ConfigurationKeys.TrimBlankLines, "null")]
    [InlineData(ConfigurationKeys.Exclude, "\"obj\"")]
    [InlineData(ConfigurationKeys.Exclude, "[1]")]
    [InlineData(ConfigurationKeys.Exclude, "[\"\"]")]
    [InlineData(ConfigurationKeys.Schema, "1")]
    public void InvalidValueIsConfigurationError(string key, string value)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, $"{{\n  // comment\n  \"{key}\": {value}\n}}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Null(diagnostic.Line);
        Assert.Equal(new DiagnosticLocation(config, 3, null), diagnostic.Location);
        Assert.Contains(key, diagnostic.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\n  \"wrap\": \"none\"\n}", 2)]
    [InlineData("{\n  \"indentSize\": 2,\n  \"indentSize\": 3\n}", 3)]
    [InlineData("{\n  \"indentSize\": 2\n  \"tabWidth\": 3\n}", 3)]
    [InlineData("[]", 1)]
    [InlineData("{}\n{}", 2)]
    public void InvalidFileIsConfigurationError(string content, int line)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(ConfigurationKeys.FileName, content);

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, line, null), diagnostic.Location);
    }

    [Theory]
    [InlineData("{\n  \"exclude\": [ \"\u00e9\" ]\n}", "The configuration file is not UTF-8.")]
    [InlineData("{\n  \"\u00e9\": 1\n}", "The configuration file is not UTF-8.")]
    [InlineData("{\n  \"exclude\": [ \"\\ud800\" ]\n}", "The configuration file is not valid JSON.")]
    public void InvalidTextIsConfigurationError(string content, string message)
    {
        using var temp = new TempDirectory();
        var config = temp.WriteBytes(ConfigurationKeys.FileName, Encoding.Latin1.GetBytes(content));

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, null, null), diagnostic.Location);
        Assert.Equal(message, diagnostic.Message);
    }

    [Fact]
    public void DiagnosticsAreOrderedByLine()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, "{\n  \"wrapLongElements\": true,\n  \"indentStyle\": \"tabs\",\n  \"wrap\": \"none\",\n  \"indentSize\": 0\n}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        Assert.Equal([2, 3, 4, 5], result.Diagnostics.Select(static x => x.Location?.Line));
    }

    [Theory]
    [InlineData("Generated/Page.xaml", true)]
    [InlineData("Views/Generated/Page.xaml", true)]
    [InlineData("Views/Page.g.xaml", true)]
    [InlineData("Legacy/Old/Page.xaml", true)]
    [InlineData("Views/Legacy/Old/Page.xaml", false)]
    [InlineData("Views/Page.xaml", false)]
    public void ExcludeIsRelativeToConfigurationFile(string relativePath, bool excluded)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "exclude": [ "Generated", "**/*.g.xaml", "Legacy/Old" ] }""");

        var result = OptionsResolver.Resolve(temp.Combine(relativePath));

        Assert.Equal(excluded, result.IsExcluded);
        Assert.Equal(["Generated", "**/*.g.xaml", "Legacy/Old"], result.Exclude);
    }

    [Fact]
    public void ChangedSettingsAreReflected()
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, """{ "indentSize": 2 }""");
        var file = temp.Combine("MainPage.xaml");

        var first = OptionsResolver.Resolve(file);
        temp.Write(ConfigurationKeys.FileName, """{ "indentSize": 6 }""");
        var second = OptionsResolver.Resolve(file);

        Assert.Equal(2, first.Options?.IndentSize);
        Assert.Equal(6, second.Options?.IndentSize);
    }
}

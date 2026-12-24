namespace BeaverKnife.FormatXaml.Core.Schemas;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;

public sealed class ConfigurationSchemaTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "$schema": "./format-xaml.schema.json", "indentSize": 2 }""")]
    [InlineData("""{ "indentStyle": "tab", "indentSize": 2, "tabWidth": 8, "wrapMode": "none", "maxAttributesOnOneLine": 0, "maxAttributesPerLine": null, "firstAttributeOnSameLine": false, "attributeIndent": "indent", "exclude": [] }""")]
    [InlineData("""{ "maxAttributesOnOneLine": 2147483647, "maxAttributesPerLine": 3 }""")]
    [InlineData("""{ "exclude": [ "Generated", "**/*.g.xaml" ] }""")]
    [InlineData("""{ "noWrapElements": [ "Setter", "clam:CategoryAxis" ], "separateMarkupExtensions": true, "separateAttributeGroups": true, "attributeGroups": [ "xmlns, xmlns:*", "Grid.Row, Grid.Ro?", "*", "*:*" ], "maxLineLength": 120, "wrapLongElements": true, "closingBracketOnNewLine": true, "spaceBeforeClosingSlash": false }""")]
    [InlineData("""{ "separateAttributeGroups": false, "attributeGroups": [], "maxLineLength": null, "wrapLongElements": false }""")]
    [InlineData("""{ "separateAttributeGroups": true }""")]
    [InlineData("""{ "separateAttributeGroups": true, "attributeGroups": [], "separateCatchAllAttributes": true }""")]
    [InlineData("""{ "attributeGroups": [ "Grid.*", "*" ], "separateCatchAllAttributes": false }""")]
    [InlineData("""{ "fillFirstLine": true, "attributeGroups": [ "*" ], "sortAttributes": true, "sortAttributesByName": false }""")]
    [InlineData("""{ "firstLineAttributes": [ "x:Key", "Grid.*", " Na?e " ] }""")]
    [InlineData("""{ "firstLineAttributes": [] }""")]
    [InlineData("""{ "indentElements": false, "breakElements": false, "inlineElements": [ "TextBlock", "local:Label" ], "maxBlankLines": 0 }""")]
    [InlineData("""{ "inlineElements": [], "maxBlankLines": null }""")]
    [InlineData("""{ "trimBlankLines": "none" }""")]
    [InlineData("""{ "trimBlankLines": "nested" }""")]
    [InlineData("""{ "trimBlankLines": "all" }""")]
    [InlineData("""{ "collapseEmptyElements": "none" }""")]
    [InlineData("""{ "collapseEmptyElements": "whitespace" }""")]
    [InlineData("""{ "sortGridChildren": true, "sortSetters": false, "visualStatesBeforeContent": true }""")]
    [InlineData("""{ "attributeGroups": [ "*" ], "sortSetters": true }""")]
    [InlineData("""{ "commentPadding": 0 }""")]
    [InlineData("""{ "indentSize": 100, "tabWidth": 100, "commentPadding": 100 }""")]
    [InlineData("""{ "commentPadding": null }""")]
    [InlineData("""{ "indentComments": true }""")]
    [InlineData("""{ "rootElementWrap": "always" }""")]
    [InlineData("""{ "rootElementWrap": "never" }""")]
    [InlineData("""{ "endOfLine": "lf", "encoding": "utf-8", "insertFinalNewline": true }""")]
    [InlineData("""{ "endOfLine": "crlf", "encoding": "utf-16be", "insertFinalNewline": false }""")]
    [InlineData("""{ "endOfLine": null, "encoding": null, "insertFinalNewline": null }""")]
    [InlineData("""{ "formatMarkupExtensions": true }""")]
    [InlineData("""{ "formatMarkupExtensions": false, "wrapMarkupExtensions": "none" }""")]
    [InlineData("""{ "formatMarkupExtensions": true, "wrapMarkupExtensions": "always", "noWrapMarkupExtensions": [ "Binding", "x:Bind" ] }""")]
    [InlineData("""{ "maxLineLength": 120, "formatMarkupExtensions": true, "wrapMarkupExtensions": "long", "noWrapMarkupExtensions": [] }""")]
    [InlineData("""{ "thicknessAttributes": [ "Margin", "*Padding", " Border?hickness " ] }""")]
    [InlineData("""{ "thicknessAttributes": [] }""")]
    public void ValidExamplesAreAccepted(string json)
    {
        Assert.True(SchemaValidator.Create(SchemaValidator.Configuration).Validate(json).IsValid);
        Assert.Empty(Resolve(json));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("""{ "unknown": 1 }""")]
    [InlineData("""{ "$schema": 1 }""")]
    [InlineData("""{ "indentStyle": "Tab" }""")]
    [InlineData("""{ "indentSize": 0 }""")]
    [InlineData("""{ "indentSize": 101 }""")]
    [InlineData("""{ "indentSize": "4" }""")]
    [InlineData("""{ "indentSize": 1.5 }""")]
    [InlineData("""{ "tabWidth": 0 }""")]
    [InlineData("""{ "tabWidth": 101 }""")]
    [InlineData("""{ "wrapMode": null }""")]
    [InlineData("""{ "maxAttributesOnOneLine": -1 }""")]
    [InlineData("""{ "maxAttributesOnOneLine": 2147483648 }""")]
    [InlineData("""{ "maxAttributesPerLine": 0 }""")]
    [InlineData("""{ "firstAttributeOnSameLine": "true" }""")]
    [InlineData("""{ "attributeIndent": "column" }""")]
    [InlineData("""{ "exclude": "Generated" }""")]
    [InlineData("""{ "exclude": [ "" ] }""")]
    [InlineData("""{ "exclude": [ " " ] }""")]
    [InlineData("""{ "exclude": [ 1 ] }""")]
    [InlineData("""{ "noWrapElements": [ "a b" ] }""")]
    [InlineData("""{ "noWrapElements": [ "a:b:c" ] }""")]
    [InlineData("""{ "separateMarkupExtensions": 1 }""")]
    [InlineData("""{ "separateAttributeGroups": "true" }""")]
    [InlineData("""{ "separateCatchAllAttributes": 1 }""")]
    [InlineData("""{ "attributeGroups": [ "a,,b" ] }""")]
    [InlineData("""{ "attributeGroups": [ "a b" ] }""")]
    [InlineData("""{ "maxLineLength": 0 }""")]
    [InlineData("""{ "wrapLongElements": true }""")]
    [InlineData("""{ "wrapLongElements": true, "maxLineLength": null }""")]
    [InlineData("""{ "wrapLongElements": "true", "maxLineLength": 120 }""")]
    [InlineData("""{ "closingBracketOnNewLine": "true" }""")]
    [InlineData("""{ "spaceBeforeClosingSlash": null }""")]
    [InlineData("""{ "fillFirstLine": 1 }""")]
    [InlineData("""{ "firstLineAttributes": "x:Name" }""")]
    [InlineData("""{ "firstLineAttributes": [ "a, b" ] }""")]
    [InlineData("""{ "firstLineAttributes": [ "a b" ] }""")]
    [InlineData("""{ "firstLineAttributes": [ "" ] }""")]
    [InlineData("""{ "firstLineAttributes": [ "a:b:c" ] }""")]
    [InlineData("""{ "sortAttributes": true }""")]
    [InlineData("""{ "sortAttributes": true, "attributeGroups": [] }""")]
    [InlineData("""{ "sortAttributesByName": "true" }""")]
    [InlineData("""{ "indentElements": "true" }""")]
    [InlineData("""{ "breakElements": null }""")]
    [InlineData("""{ "inlineElements": [ "a b" ] }""")]
    [InlineData("""{ "inlineElements": "Run" }""")]
    [InlineData("""{ "maxBlankLines": -1 }""")]
    [InlineData("""{ "maxBlankLines": 1.5 }""")]
    [InlineData("""{ "trimBlankLines": "All" }""")]
    [InlineData("""{ "trimBlankLines": false }""")]
    [InlineData("""{ "collapseEmptyElements": "all" }""")]
    [InlineData("""{ "collapseEmptyElements": false }""")]
    [InlineData("""{ "sortGridChildren": "true" }""")]
    [InlineData("""{ "sortSetters": true }""")]
    [InlineData("""{ "sortSetters": true, "attributeGroups": [] }""")]
    [InlineData("""{ "sortSetters": "attributes", "attributeGroups": [ "*" ] }""")]
    [InlineData("""{ "visualStatesBeforeContent": "first" }""")]
    [InlineData("""{ "commentPadding": -1 }""")]
    [InlineData("""{ "commentPadding": 101 }""")]
    [InlineData("""{ "commentPadding": "1" }""")]
    [InlineData("""{ "indentComments": "true" }""")]
    [InlineData("""{ "rootElementWrap": "Always" }""")]
    [InlineData("""{ "rootElementWrap": null }""")]
    [InlineData("""{ "endOfLine": "cr" }""")]
    [InlineData("""{ "endOfLine": "CRLF" }""")]
    [InlineData("""{ "endOfLine": "null" }""")]
    [InlineData("""{ "encoding": "utf8" }""")]
    [InlineData("""{ "encoding": "shift_jis" }""")]
    [InlineData("""{ "encoding": "utf-16" }""")]
    [InlineData("""{ "insertFinalNewline": "true" }""")]
    [InlineData("""{ "insertFinalNewline": 1 }""")]
    [InlineData("""{ "formatMarkupExtensions": "true" }""")]
    [InlineData("""{ "wrapMarkupExtensions": "always" }""")]
    [InlineData("""{ "formatMarkupExtensions": false, "wrapMarkupExtensions": "always" }""")]
    [InlineData("""{ "formatMarkupExtensions": true, "wrapMarkupExtensions": "long" }""")]
    [InlineData("""{ "formatMarkupExtensions": true, "wrapMarkupExtensions": "long", "maxLineLength": null }""")]
    [InlineData("""{ "formatMarkupExtensions": true, "wrapMarkupExtensions": "Always" }""")]
    [InlineData("""{ "formatMarkupExtensions": true, "wrapMarkupExtensions": null }""")]
    [InlineData("""{ "noWrapMarkupExtensions": "Binding" }""")]
    [InlineData("""{ "noWrapMarkupExtensions": [ "a b" ] }""")]
    [InlineData("""{ "thicknessAttributes": "Margin" }""")]
    [InlineData("""{ "thicknessAttributes": [ "Margin, Padding" ] }""")]
    [InlineData("""{ "thicknessAttributes": [ "" ] }""")]
    public void InvalidExamplesAreRejected(string json)
    {
        Assert.False(SchemaValidator.Create(SchemaValidator.Configuration).Validate(json).IsValid);
        Assert.NotEmpty(Resolve(json));
    }

    [Fact]
    public void KeysFollowConfigurationKeys()
    {
        var keys = ConfigurationKeys.All.Append(ConfigurationKeys.Exclude).ToList();

        using var configuration = JsonDocument.Parse(SchemaValidator.Read(SchemaValidator.Configuration));
        var properties = configuration.RootElement.GetProperty("properties").EnumerateObject().Select(static x => x.Name);
        Assert.Equal(keys.Prepend(ConfigurationKeys.Schema), properties);

        using var configShow = JsonDocument.Parse(SchemaValidator.Read(SchemaValidator.ConfigShow));
        var values = configShow.RootElement.GetProperty("$defs").GetProperty("value").GetProperty("properties").GetProperty("key").GetProperty("enum").EnumerateArray().Select(static x => x.GetString());
        Assert.Equal(keys, values);
    }

    [Fact]
    public void DefaultsFollowOptions()
    {
        using var temp = new TempDirectory();
        using var configuration = JsonDocument.Parse(SchemaValidator.Read(SchemaValidator.Configuration));
        var properties = configuration.RootElement.GetProperty("properties");

        var values = OptionsResolver.Resolve(temp.Combine("MainPage.xaml")).Values.Where(static x => x.Key != ConfigurationKeys.TabWidth);
        Assert.All(values, x => Assert.Equal(GetDefault(properties.GetProperty(x.Key)), x.Items ?? [x.Value]));
    }

    private static IEnumerable<string?> GetDefault(JsonElement property)
    {
        var value = property.GetProperty("default");
        return value.ValueKind switch
        {
            JsonValueKind.Array => value.EnumerateArray().Select(static x => x.GetString()),
            JsonValueKind.String => [value.GetString()],
            _ => [value.GetRawText()]
        };
    }

    private static IReadOnlyList<Diagnostic> Resolve(string json)
    {
        using var temp = new TempDirectory();
        temp.Write(ConfigurationKeys.FileName, json);
        return OptionsResolver.Resolve(temp.Combine("MainPage.xaml")).Diagnostics;
    }
}

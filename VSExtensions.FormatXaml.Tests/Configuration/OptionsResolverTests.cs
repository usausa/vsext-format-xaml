namespace VSExtensions.FormatXaml.Core.Configuration;

using VSExtensions.FormatXaml.Core.Diagnostics;
using VSExtensions.FormatXaml.Core.Options;
using VSExtensions.FormatXaml.Core.Syntax;

public sealed class OptionsResolverTests
{
    [Fact]
    public void DefaultsAreUsedWithoutSettings()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default, result.Options);
        Assert.All(result.Values, static x => Assert.Equal(OptionOrigin.Default, x.Origin));
        Assert.Equal(EditorConfigKeys.All, result.Values.Select(static x => x.Key));
    }

    [Fact]
    public void AllKeysAreApplied()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", """
            root = true

            [*.{xaml,axaml}]
            indent_style = tab
            indent_size = 2
            tab_width = 8
            xaml_formatter_wrap_mode = none
            xaml_formatter_max_attributes_on_one_line = 0
            xaml_formatter_max_attributes_per_line = none
            xaml_formatter_first_attribute_on_same_line = false
            xaml_formatter_dialect = avalonia
            """);

        var result = OptionsResolver.Resolve(temp.Combine("MainView.axaml"));

        Assert.Empty(result.Diagnostics);
        var expected = new FormatterOptions
        {
            Dialect = XamlDialect.Avalonia,
            WrapMode = WrapMode.None,
            MaxAttributesOnOneLine = 0,
            MaxAttributesPerLine = null,
            FirstAttributeOnSameLine = false,
            IndentStyle = IndentStyle.Tab,
            IndentSize = 2,
            TabWidth = 8
        };
        Assert.Equal(expected, result.Options);
    }

    [Fact]
    public void RootStopsParentSearch()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nxaml_formatter_wrap_mode = none\nindent_size = 2\n");
        temp.Write("src/.editorconfig", "root = true\n[*.xaml]\nindent_size = 3\n");
        temp.Write("src/Views/.editorconfig", "[*.xaml]\nxaml_formatter_dialect = maui11\n");

        var result = OptionsResolver.Resolve(temp.Combine("src/Views/MainPage.xaml"));

        Assert.NotNull(result.Options);
        Assert.Equal(WrapMode.Attributes, result.Options.WrapMode);
        Assert.Equal(3, result.Options.IndentSize);
        Assert.Equal(XamlDialect.Maui11, result.Options.Dialect);
    }

    [Fact]
    public void LaterSectionsAndNearerFilesWin()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_size = 2\nxaml_formatter_dialect = xml\n[Views/*.xaml]\nxaml_formatter_dialect = maui11\n");
        temp.Write("Views/Sub/.editorconfig", "[*]\nindent_size = 6\n");

        var page = OptionsResolver.Resolve(temp.Combine("Views/MainPage.xaml"));
        var nested = OptionsResolver.Resolve(temp.Combine("Views/Sub/Item.xaml"));
        var other = OptionsResolver.Resolve(temp.Combine("App.xaml"));

        Assert.Equal(XamlDialect.Maui11, page.Options?.Dialect);
        Assert.Equal(2, page.Options?.IndentSize);
        Assert.Equal(XamlDialect.Xml, nested.Options?.Dialect);
        Assert.Equal(6, nested.Options?.IndentSize);
        Assert.Equal(XamlDialect.Xml, other.Options?.Dialect);
    }

    [Fact]
    public void UnsetRestoresDefault()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_size = 2\nxaml_formatter_dialect = maui11\n");
        temp.Write("Views/.editorconfig", "[*.xaml]\nindent_size = unset\nxaml_formatter_dialect = UNSET\n");

        var result = OptionsResolver.Resolve(temp.Combine("Views/MainPage.xaml"));

        Assert.Equal(FormatterOptions.Default, result.Options);
        Assert.All(result.Values, static x => Assert.Equal(OptionOrigin.Default, x.Origin));
    }

    [Fact]
    public void IndentSizeTabUsesTabWidth()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_style = tab\nindent_size = tab\ntab_width = 3\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal(3, result.Options?.IndentSize);
        Assert.Equal(3, result.Options?.TabWidth);
    }

    [Fact]
    public void TabWidthDefaultsToIndentSize()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_size = 2\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal(2, result.Options?.IndentSize);
        Assert.Equal(2, result.Options?.TabWidth);
    }

    [Fact]
    public void KeysAndValuesAreCaseInsensitive()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nXAML_Formatter_Wrap_Mode = None\nXAML_FORMATTER_DIALECT = MAUI11\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Equal(WrapMode.None, result.Options?.WrapMode);
        Assert.Equal(XamlDialect.Maui11, result.Options?.Dialect);
    }

    [Fact]
    public void OtherToolKeysAreIgnored()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nend_of_line = lf\ndotnet_style_qualification_for_field = true\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Empty(result.Diagnostics);
        Assert.Equal(FormatterOptions.Default, result.Options);
    }

    [Fact]
    public void OriginIsReported()
    {
        using var temp = new TempDirectory();
        var config = temp.Write(".editorconfig", "root = true\n[*.xaml]\nxaml_formatter_dialect = xml\n\n[Views/*.xaml]\nxaml_formatter_dialect = maui11\n");

        var result = OptionsResolver.Resolve(temp.Combine("Views/MainPage.xaml"));

        var dialect = Assert.Single(result.Values, static x => x.Key == EditorConfigKeys.Dialect);
        Assert.Equal(new ResolvedValue(EditorConfigKeys.Dialect, "maui11", OptionOrigin.EditorConfig, config, 6), dialect);
    }

    [Theory]
    [InlineData(EditorConfigKeys.IndentStyle, "spaces")]
    [InlineData(EditorConfigKeys.IndentSize, "0")]
    [InlineData(EditorConfigKeys.TabWidth, "-1")]
    [InlineData(EditorConfigKeys.WrapMode, "groups")]
    [InlineData(EditorConfigKeys.MaxAttributesOnOneLine, "-1")]
    [InlineData(EditorConfigKeys.MaxAttributesOnOneLine, "2147483648")]
    [InlineData(EditorConfigKeys.MaxAttributesPerLine, "0")]
    [InlineData(EditorConfigKeys.MaxAttributesPerLine, "1.5")]
    [InlineData(EditorConfigKeys.FirstAttributeOnSameLine, "yes")]
    [InlineData(EditorConfigKeys.Dialect, "wpf")]
    public void InvalidValueIsConfigurationError(string key, string value)
    {
        using var temp = new TempDirectory();
        var config = temp.Write(".editorconfig", $"root = true\n\n[*.xaml]\n{key} = {value}\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Null(diagnostic.Line);
        Assert.Equal(new DiagnosticLocation(config, 4, null), diagnostic.Location);
        Assert.Contains(key, diagnostic.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void UnknownKeyIsConfigurationError()
    {
        using var temp = new TempDirectory();
        var config = temp.Write(".editorconfig", "root = true\n[*.xaml]\nxaml_formatter_wrap = none\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"));

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidConfiguration, diagnostic.Code);
        Assert.Equal(new DiagnosticLocation(config, 3, null), diagnostic.Location);
    }

    [Fact]
    public void ExplicitValuesWin()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nxaml_formatter_dialect = xml\nindent_size = 2\n");
        var overrides = new Dictionary<string, string>
        {
            [EditorConfigKeys.Dialect] = "maui11",
            [EditorConfigKeys.IndentSize] = "unset"
        };

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"), overrides);

        Assert.Equal(XamlDialect.Maui11, result.Options?.Dialect);
        Assert.Equal(4, result.Options?.IndentSize);
        var dialect = Assert.Single(result.Values, static x => x.Key == EditorConfigKeys.Dialect);
        Assert.Equal(new ResolvedValue(EditorConfigKeys.Dialect, "maui11", OptionOrigin.Explicit, null, null), dialect);
    }

    [Theory]
    [InlineData(EditorConfigKeys.Dialect, "wpf")]
    [InlineData("xaml_formatter_unknown", "1")]
    public void InvalidExplicitValueIsArgumentError(string key, string value)
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n");

        var result = OptionsResolver.Resolve(temp.Combine("MainPage.xaml"), new Dictionary<string, string> { [key] = value });

        Assert.Null(result.Options);
        var diagnostic = Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticCodes.InvalidArgument, diagnostic.Code);
        Assert.Null(diagnostic.Location);
    }

    [Fact]
    public void ChangedSettingsAreReflected()
    {
        using var temp = new TempDirectory();
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_size = 2\n");
        var file = temp.Combine("MainPage.xaml");

        var first = OptionsResolver.Resolve(file);
        temp.Write(".editorconfig", "root = true\n[*.xaml]\nindent_size = 6\n");
        var second = OptionsResolver.Resolve(file);

        Assert.Equal(2, first.Options?.IndentSize);
        Assert.Equal(6, second.Options?.IndentSize);
    }
}

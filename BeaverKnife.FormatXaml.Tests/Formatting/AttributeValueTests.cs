namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class AttributeValueTests
{
    private static readonly FormatterOptions MarkupExtensionOptions = FormatterOptions.Default with { FormatMarkupExtensions = true };

    private static readonly FormatterOptions WrapOptions = MarkupExtensionOptions with { WrapMarkupExtensions = MarkupExtensionWrap.Always };

    private static readonly FormatterOptions ThicknessOptions = FormatterOptions.Default with { ThicknessAttributes = ["Margin", "Padding", "*Thickness"] };

    [Theory]
    [InlineData("{Binding  Name}", "{Binding Name}")]
    [InlineData("{ Binding Name }", "{Binding Name}")]
    [InlineData("{x:Null }", "{x:Null}")]
    [InlineData("{Binding Path = Name , Mode = OneWay}", "{Binding Path=Name, Mode=OneWay}")]
    [InlineData("{Binding Name,Converter={StaticResource  Converter}}", "{Binding Name, Converter={StaticResource Converter}}")]
    [InlineData("{local:Custom  A,B}", "{local:Custom A, B}")]
    [InlineData("{Binding Name,\n         Mode=OneWay}", "{Binding Name, Mode=OneWay}")]
    [InlineData("{Binding Name ,\n\tMode=OneWay}", "{Binding Name, Mode=OneWay}")]
    [InlineData("{Binding StringFormat='{}{0:N2}' ,Mode=OneWay}", "{Binding StringFormat='{}{0:N2}', Mode=OneWay}")]
    [InlineData("{Binding StringFormat={}{0:N2} ,Mode=OneWay}", "{Binding StringFormat={}{0:N2}, Mode=OneWay}")]
    [InlineData("{Binding Path=(Grid.Row) , RelativeSource={RelativeSource  Self}}", "{Binding Path=(Grid.Row), RelativeSource={RelativeSource Self}}")]
    [InlineData("{Binding Items[0] ,Mode=OneWay}", "{Binding Items[0], Mode=OneWay}")]
    [InlineData("{Binding Some Name ,Mode=OneWay}", "{Binding Some Name, Mode=OneWay}")]
    [InlineData("{AppThemeBinding Light=Red,  Dark=Blue}", "{AppThemeBinding Light=Red, Dark=Blue}")]
    [InlineData("{x:Static  local:Colors.Primary}", "{x:Static local:Colors.Primary}")]
    public void MarkupExtensionsAreNormalized(string value, string expected)
    {
        Assert.Equal($"<Label Text=\"{expected}\" />", Format($"<Label Text=\"{value}\" />", MarkupExtensionOptions));
    }

    [Theory]
    [InlineData("{Count  * 2}")]
    [InlineData("{}{Binding  Name}")]
    [InlineData(" {Binding  Name}")]
    [InlineData("{Binding  Name} ")]
    [InlineData("{Binding\n Name ,Mode=OneWay}")]
    [InlineData("{Binding \nName ,Mode=OneWay}")]
    [InlineData("{Binding Name\n, Mode=OneWay}")]
    [InlineData("{Binding StringFormat='a'\n, Mode=OneWay}")]
    [InlineData("{Binding Path=\nName ,Mode=OneWay}")]
    [InlineData("{Binding Name ,Mode=OneWay\n}")]
    [InlineData("{Binding Name ,Converter={StaticResource X}\n}")]
    [InlineData("{Binding Name\\, A ,Mode=OneWay}")]
    [InlineData("{Binding Text='a&amp;b' ,Mode=OneWay}")]
    [InlineData("{Binding Path=Items[0, 1] ,Mode=OneWay}")]
    [InlineData("{Binding Name ,Mode=OneWay ,}")]
    [InlineData("{Binding Name , ,Mode=OneWay}")]
    [InlineData("{Binding Na'me' ,Mode=OneWay}")]
    [InlineData("{Binding 'Name ,Mode=OneWay}")]
    [InlineData("{Binding Path=A=B ,Mode=OneWay}")]
    [InlineData("{Binding Name ,Mode=One\tWay}")]
    [InlineData("{Binding Name ,Converter={Unknown  X}}")]
    [InlineData("{x:Bind local:Helper.Format(Value, 'a') ,Mode=OneWay}")]
    [InlineData("{Custom.Thing  A}")]
    [InlineData("{x:Static.Thing  A}")]
    public void MarkupExtensionsThatCannotBeParsedAreKept(string value)
    {
        var source = $"<Label Text=\"{value}\" />";

        Assert.Equal(source, Format(source, MarkupExtensionOptions));
    }

    [Fact]
    public void MarkupExtensionsAreKeptByDefault()
    {
        const string source = "<Label Text=\"{Binding  Name}\" />";

        Assert.Equal(source, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void FormattedValuesAreMeasured()
    {
        var options = MarkupExtensionOptions with { MaxAttributesOnOneLine = 3, MaxLineLength = 40, WrapLongElements = true };

        Assert.Equal(
            "<Label Text=\"{Binding Name}\" Margin=\"1\" />",
            Format("<Label Text=\"{Binding     Name     }\" Margin=\"1\" />", options));
    }

    [Fact]
    public void SpacesAroundEqualsAreRemovedWithFormattedValues()
    {
        Assert.Equal(
            "<Label Text=\"{Binding Name}\" Margin=\"1\" />",
            Format("<Label Text = \"{Binding  Name}\" Margin =\"1\" />", MarkupExtensionOptions));
    }

    [Fact]
    public void ReorderedAttributesAreFormatted()
    {
        var options = MarkupExtensionOptions with { AttributeGroups = ["Margin", "Text"], SortAttributes = true };

        Assert.Equal(
            "<Label Margin=\"1\" Text=\"{Binding Name}\" />",
            Format("<Label Text=\"{Binding  Name}\" Margin=\"1\" />", options));
    }

    [Theory]
    [InlineData("<Label A=\"1\" TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" Text=\"a\" />")]
    [InlineData("<Label A=\"1\" TextColor\n=\t \"{AppThemeBinding Light=Red, Dark=Blue}\" Text=\"a\" />")]
    public void MarkupExtensionsAreWrappedAfterCommas(string source)
    {
        Assert.Equal(
            "<Label A=\"1\"\n       TextColor=\"{AppThemeBinding Light=Red,\n                                   Dark=Blue}\"\n       Text=\"a\" />",
            Format(source, WrapOptions));
    }

    [Fact]
    public void NestedMarkupExtensionsAreWrapped()
    {
        Assert.Equal(
            "<Label A=\"1\"\n       B=\"2\"\n       TextColor=\"{OnPlatform Default={AppThemeBinding Light=Red,\n                                                       Dark=Blue},\n                              iOS=Green}\" />",
            Format("<Label A=\"1\" B=\"2\" TextColor=\"{OnPlatform Default={AppThemeBinding Light=Red, Dark=Blue}, iOS=Green}\" />", WrapOptions));
    }

    [Fact]
    public void FirstAttributeIsWrappedOnElementLine()
    {
        Assert.Equal(
            "<Label TextColor=\"{AppThemeBinding Light=Red,\n                                   Dark=Blue}\"\n       A=\"1\"\n       B=\"2\" />",
            Format("<Label TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" A=\"1\" B=\"2\" />", WrapOptions));
    }

    [Theory]
    [InlineData("<Label Text=\"{Binding Name, Mode=OneWay}\" />", "<Label Text=\"{Binding Name,\n                      Mode=OneWay}\"\n/>")]
    [InlineData("<Label Text=\"{Binding Name, Mode=OneWay}\"></Label>", "<Label Text=\"{Binding Name,\n                      Mode=OneWay}\"\n/>")]
    [InlineData("<Label Text=\"{Binding Name, Mode=OneWay}\"><A /></Label>", "<Label Text=\"{Binding Name,\n                      Mode=OneWay}\"\n>\n    <A />\n</Label>")]
    [InlineData("<Label Text=\"{Binding Name}\" />", "<Label Text=\"{Binding Name}\" />")]
    public void ClosingBracketFollowsWrappedMarkupExtension(string source, string expected)
    {
        var options = WrapOptions with { MaxAttributesOnOneLine = 0, NoWrapMarkupExtensions = [], ClosingBracketOnNewLine = true };

        Assert.Equal(expected, Format(source, options));
    }

    [Fact]
    public void WrappedMarkupExtensionsKeepTabs()
    {
        Assert.Equal(
            "<Grid>\n\t<Label A=\"1\"\n\t       B=\"2\"\n\t       TextColor=\"{AppThemeBinding Light=Red,\n\t                                   Dark=Blue}\" />\n</Grid>",
            Format("<Grid>\n<Label A=\"1\" B=\"2\" TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" />\n</Grid>", WrapOptions with { IndentStyle = IndentStyle.Tab }));
    }

    [Fact]
    public void WrappedMarkupExtensionsAreJoinedWhenNotWrapped()
    {
        Assert.Equal(
            "<Label A=\"1\"\n       B=\"2\"\n       TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" />",
            Format("<Label A=\"1\" B=\"2\" TextColor=\"{AppThemeBinding Light=Red,\n                                   Dark=Blue}\" />", MarkupExtensionOptions));
    }

    [Theory]
    [InlineData("<Label TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       Text=\"{Binding Name, Mode=OneWay}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       Text=\"{x:Bind Name, Mode=OneWay}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       x:Key=\"{local:Key A, B}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       Text=\"{local:Bind Name, x:SuppressXamlTrimWarnings=True}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       TextColor=\"{StaticResource Primary}\" />")]
    [InlineData("<Label A=\"1\"\n       B=\"2\"\n       Text=\"{OnPlatform {Binding Name}}\" />")]
    public void MarkupExtensionsThatAreNotWrapped(string source)
    {
        Assert.Equal(source, Format(source, WrapOptions));
    }

    [Fact]
    public void NoWrapMarkupExtensionsCanBeChanged()
    {
        Assert.Equal(
            "<Label A=\"1\"\n       B=\"2\"\n       Text=\"{Binding Name,\n                      Mode=OneWay}\" />",
            Format("<Label A=\"1\" B=\"2\" Text=\"{Binding Name, Mode=OneWay}\" />", WrapOptions with { NoWrapMarkupExtensions = [] }));
    }

    [Fact]
    public void LongMarkupExtensionsAreWrapped()
    {
        var options = MarkupExtensionOptions with { WrapMarkupExtensions = MarkupExtensionWrap.LongLines, MaxLineLength = 50, NoWrapMarkupExtensions = [] };

        Assert.Equal(
            "<Label A=\"1\"\n       B=\"2\"\n       TextColor=\"{AppThemeBinding Light=Red,\n                                   Dark=Blue}\"\n       Text=\"{Binding Name, Mode=OneWay}\" />",
            Format("<Label A=\"1\" B=\"2\" TextColor=\"{AppThemeBinding Light=Red, Dark=Blue}\" Text=\"{Binding Name, Mode=OneWay}\" />", options));
    }

    [Theory]
    [InlineData("Margin", "1, 2, 3, 4", "1,2,3,4")]
    [InlineData("Padding", "1 ,2", "1,2")]
    [InlineData("BorderThickness", " 1 , 2 ", " 1,2 ")]
    [InlineData("Margin", "-1.5,+2e1, 3px", "-1.5,+2e1,3px")]
    public void ThicknessValuesAreNormalized(string name, string value, string expected)
    {
        Assert.Equal($"<Grid {name}=\"{expected}\" />", Format($"<Grid {name}=\"{value}\" />", ThicknessOptions));
    }

    [Theory]
    [InlineData("Margin", "1 2 3 4")]
    [InlineData("Margin", "1")]
    [InlineData("Margin", "{StaticResource Space}")]
    [InlineData("Margin", "1, a")]
    [InlineData("Margin", "1,,2")]
    [InlineData("Margin", "1,\t2")]
    [InlineData("Margin", "1,\n2")]
    [InlineData("Width", "1, 2")]
    public void ThicknessValuesThatCannotBeNormalizedAreKept(string name, string value)
    {
        var source = $"<Grid {name}=\"{value}\" />";

        Assert.Equal(source, Format(source, ThicknessOptions));
    }

    [Theory]
    [InlineData("<Setter Property=\"Margin\" Value=\"1, 2\" />", "<Setter Property=\"Margin\" Value=\"1,2\" />")]
    [InlineData("<Setter Value=\"1, 2\" Property=\"BorderThickness\" />", "<Setter Value=\"1,2\" Property=\"BorderThickness\" />")]
    [InlineData("<Setter Property=\"Width\" Value=\"1, 2\" />", "<Setter Property=\"Width\" Value=\"1, 2\" />")]
    [InlineData("<my:Setter Property=\"Margin\" Value=\"1, 2\" />", "<my:Setter Property=\"Margin\" Value=\"1, 2\" />")]
    public void SetterValuesFollowProperty(string source, string expected)
    {
        Assert.Equal(expected, Format(source, ThicknessOptions));
    }

    [Theory]
    [InlineData("{Binding Name}", true)]
    [InlineData("{Binding  Name }", true)]
    [InlineData("{Binding Other}", false)]
    [InlineData("{Binding Na me}", false)]
    [InlineData("{Binding Name\"}", false)]
    public void SafetyCheckComparesMarkupExtensions(string replacement, bool expected)
    {
        const string source = "<Label Text=\"{Binding   Name}\" />";

        Assert.Equal(expected, IsSafe(source, new TextEdit(13, 16, replacement), MarkupExtensionOptions));
    }

    [Theory]
    [InlineData("1,2", true)]
    [InlineData("1 , 2", true)]
    [InlineData("1,3", false)]
    [InlineData("1 2", false)]
    public void SafetyCheckComparesThickness(string replacement, bool expected)
    {
        const string source = "<Grid Margin=\"1, 2\" />";

        Assert.Equal(expected, IsSafe(source, new TextEdit(14, 4, replacement), ThicknessOptions));
    }

    [Fact]
    public void SafetyCheckRejectsValueEditsWhenDisabled()
    {
        Assert.False(IsSafe("<Label Text=\"{Binding   Name}\" />", new TextEdit(13, 16, "{Binding Name}"), FormatterOptions.Default));
    }

    [Fact]
    public void SafetyCheckRejectsPartialValueEdits()
    {
        Assert.False(IsSafe("<Label Text=\"{Binding   Name}\" />", new TextEdit(14, 15, "Binding Name}"), MarkupExtensionOptions));
    }

    [Fact]
    public void SafetyCheckComparesValuesOfReorderedAttributes()
    {
        const string source = "<Label Text=\"{Binding  Name}\" Margin=\"1\" />";
        var options = MarkupExtensionOptions with { AttributeGroups = ["Margin", "Text"], SortAttributes = true };

        Assert.True(IsSafe(source, new TextEdit(6, 35, " Margin=\"1\" Text=\"{Binding Name}\" "), options));
        Assert.False(IsSafe(source, new TextEdit(6, 35, " Margin=\"1\" Text=\"{Binding Other}\" "), options));
    }

    [Fact]
    public void WrapRequiresFormat()
    {
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { WrapMarkupExtensions = MarkupExtensionWrap.Always }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void LongWrapRequiresMaxLineLength()
    {
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", MarkupExtensionOptions with { WrapMarkupExtensions = MarkupExtensionWrap.LongLines }, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("a b")]
    [InlineData("a:b:c")]
    public void InvalidNoWrapNamesAreRejected(string name)
    {
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", MarkupExtensionOptions with { NoWrapMarkupExtensions = [name] }, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("")]
    [InlineData("Margin, Padding")]
    [InlineData("a:b:c")]
    public void InvalidThicknessPatternsAreRejected(string pattern)
    {
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { ThicknessAttributes = [pattern] }, TestContext.Current.CancellationToken));
    }

    private static bool IsSafe(string source, TextEdit edit, FormatterOptions options)
    {
        var tokens = XamlScanner.Scan(source, TestContext.Current.CancellationToken).Tokens.Span;
        return XamlFormatter.IsSafe(source, [edit], tokens, options, false, TestContext.Current.CancellationToken);
    }

    private static string Format(string source, FormatterOptions options)
    {
        var token = TestContext.Current.CancellationToken;
        var result = XamlFormatter.Format(source, options, token);
        Assert.Equal(FormatStatus.Success, result.Status);

        var output = TextEdits.Apply(source, result.Edits);
        var second = XamlFormatter.Format(output, options, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);
        return output;
    }
}

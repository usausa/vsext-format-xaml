namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class EmptyElementTests
{
    private const string CodeNamespace = "xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\"";

    [Theory]
    [InlineData("<Grid></Grid>", "<Grid />")]
    [InlineData("<Grid A=\"1\"></Grid>", "<Grid A=\"1\" />")]
    [InlineData("<Grid A=\"1\" ></Grid >", "<Grid A=\"1\" />")]
    [InlineData("<Grid> </Grid>", "<Grid> </Grid>")]
    [InlineData("<Grid>\n</Grid>", "<Grid>\n</Grid>")]
    [InlineData("<A><B></B></A>", "<A>\n    <B />\n</A>")]
    [InlineData("<A>\n    <B></B><!-- c -->\n</A>", "<A>\n    <B /><!-- c -->\n</A>")]
    [InlineData("<Grid><!-- c --></Grid>", "<Grid><!-- c --></Grid>")]
    [InlineData("<Grid><![CDATA[]]></Grid>", "<Grid><![CDATA[]]></Grid>")]
    [InlineData("<Grid><?pi?></Grid>", "<Grid><?pi?></Grid>")]
    [InlineData("<TextBlock>A<Run></Run>B</TextBlock>", "<TextBlock>A<Run />B</TextBlock>")]
    [InlineData("<A xml:space=\"preserve\"><B></B></A>", "<A xml:space=\"preserve\"><B></B></A>")]
    [InlineData("<A xml:space=\"preserve\"></A>", "<A xml:space=\"preserve\"></A>")]
    [InlineData("<A " + CodeNamespace + "><x:Code></x:Code></A>", "<A " + CodeNamespace + ">\n    <x:Code></x:Code>\n</A>")]
    [InlineData("<x:String x:Key=\"A\"></x:String>", "<x:String x:Key=\"A\"></x:String>")]
    [InlineData("<String></String>", "<String></String>")]
    [InlineData("<Point X=\"1\" Y=\"2\"></Point>", "<Point X=\"1\" Y=\"2\"></Point>")]
    [InlineData("<Thickness x:Key=\"A\" ></Thickness >", "<Thickness x:Key=\"A\"></Thickness>")]
    [InlineData("<Grid xml:space=\"default\" ></Grid >", "<Grid xml:space=\"default\"></Grid>")]
    [InlineData("<A xml:space=\"preserve\"><B xml:space=\"default\"></B> c</A>", "<A xml:space=\"preserve\"><B xml:space=\"default\"></B> c</A>")]
    [InlineData("<Grid xml:lang=\"ja\"></Grid>", "<Grid xml:lang=\"ja\" />")]
    [InlineData("<x:StringItem></x:StringItem>", "<x:StringItem />")]
    [InlineData("<local:ColorConverter x:Key=\"A\"></local:ColorConverter>", "<local:ColorConverter x:Key=\"A\" />")]
    public void EmptyElementsAreCollapsed(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<Grid> </Grid>", "<Grid />")]
    [InlineData("<Grid>\n\n</Grid>", "<Grid />")]
    [InlineData("<Grid>\n</Grid\n>", "<Grid />")]
    [InlineData("<A>\n  <B A=\"1\">\n  </B>\n</A>", "<A>\n    <B A=\"1\" />\n</A>")]
    [InlineData("<Grid>&#32;</Grid>", "<Grid>&#32;</Grid>")]
    [InlineData("<Grid> <!-- c --> </Grid>", "<Grid>\n    <!-- c -->\n</Grid>")]
    [InlineData("<A xml:space=\"preserve\"><B> </B></A>", "<A xml:space=\"preserve\"><B> </B></A>")]
    [InlineData("<A><x:String></x:String><x:String x:Key=\"k\"> </x:String></A>", "<A>\n    <x:String></x:String>\n    <x:String x:Key=\"k\"> </x:String>\n</A>")]
    [InlineData("<A><x:Arguments> </x:Arguments></A>", "<A>\n    <x:Arguments> </x:Arguments>\n</A>")]
    [InlineData("<Color>\n</Color>", "<Color>\n</Color>")]
    public void WhitespaceElementsAreCollapsed(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { CollapseEmptyElements = CollapseEmptyElements.Whitespace }));
    }

    [Fact]
    public void RequiredEndTagsAreKept()
    {
        string[] names =
        [
            "Arguments", "BackgroundSizing", "Boolean", "Brush", "CacheMode", "Color", "CornerRadius", "Double", "Duration", "FontFamily", "FontWeight", "GeneratorPosition",
            "Geometry", "GridLength", "HorizontalAlignment", "IconElement", "ImageSource", "Int32", "KeyGesture", "KeyTime", "ListViewItemPresenterCheckMode", "Matrix",
            "Matrix3D", "Point", "PropertyPath", "Rect", "RepeatBehavior", "RoutedEvent", "ScrollingIndicatorMode", "Single", "Size", "String", "Symbol", "TextTrimming",
            "Thickness", "TimeSpan", "Transform", "Type", "Uri", "VerticalAlignment", "Visibility", "XmlLanguage"
        ];

        Assert.All(names, static x => Assert.Equal($"<p:{x}></p:{x}>", Format($"<p:{x}></p:{x}>", FormatterOptions.Default)));
    }

    [Theory]
    [InlineData("<Grid></Grid>", "<Grid></Grid>")]
    [InlineData("<Grid> </Grid>", "<Grid> </Grid>")]
    [InlineData("<Grid A=\"1\" ></Grid>", "<Grid A=\"1\"></Grid>")]
    [InlineData("<Grid></Grid  >", "<Grid></Grid>")]
    public void CollapseCanBeDisabled(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { CollapseEmptyElements = CollapseEmptyElements.None }));
    }

    [Theory]
    [InlineData(false, false, "<Button A=\"1\"\n        B=\"2\"\n        C=\"3\" />")]
    [InlineData(true, false, "<Button A=\"1\"\n        B=\"2\"\n        C=\"3\"\n/>")]
    [InlineData(false, true, "<Button A=\"1\"\n        B=\"2\"\n        C=\"3\"/>")]
    public void CollapsedElementsFollowClosingOptions(bool closingBracketOnNewLine, bool noSpace, string expected)
    {
        var options = FormatterOptions.Default with { ClosingBracketOnNewLine = closingBracketOnNewLine, SpaceBeforeClosingSlash = !noSpace };

        Assert.Equal(expected, Format("<Button A=\"1\" B=\"2\" C=\"3\"></Button>", options));
    }

    [Fact]
    public void CollapsedElementsAreSorted()
    {
        var options = FormatterOptions.Default with { SortAttributes = true, AttributeGroups = ["Margin", "*"] };

        Assert.Equal("<Grid>\n    <Label Margin=\"1\" Text=\"t\" />\n</Grid>", Format("<Grid><Label Text=\"t\" Margin=\"1\">\n</Label></Grid>", options with { CollapseEmptyElements = CollapseEmptyElements.Whitespace }));
    }

    [Theory]
    [InlineData("<A><B x=\"1\"></B></A>", ">", "</B>", " />", true)]
    [InlineData("<A><B x=\"1\" > </B></A>", " >", "</B>", " />", true)]
    [InlineData("<A><B x=\"1\"></B></A>", ">", "</B>", "/>x", false)]
    [InlineData("<A><B x=\"1\"></B></A>", ">", "</B", " />", false)]
    [InlineData("<A><B x=\"1\"></B></A>", "1\">", "</B>", " />", false)]
    [InlineData("<A><B x=\"1\"></B><C></C></A>", ">", "</C>", " />", false)]
    [InlineData("<A><B x=\"1\"><!-- c --></B></A>", ">", "</B>", " />", false)]
    public void SafetyCheckAcceptsOnlyCollapse(string source, string start, string end, string replacement, bool expected)
    {
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;
        var offset = source.IndexOf(start, source.IndexOf("<B", StringComparison.Ordinal), StringComparison.Ordinal);
        var length = source.IndexOf(end, offset, StringComparison.Ordinal) + end.Length - offset;

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(offset, length, replacement)], tokens, FormatterOptions.Default, false, token));
    }

    [Theory]
    [InlineData(" Margin=\"2\" Padding=\"1\" />", true)]
    [InlineData(" Margin=\"2\" Padding=\"9\" />", false)]
    [InlineData(" Margin=\"2\" />", false)]
    public void SafetyCheckComparesCollapsedAttributes(string replacement, bool expected)
    {
        const string source = "<Label Padding=\"1\" Margin=\"2\"></Label>";
        var token = TestContext.Current.CancellationToken;
        var tokens = XamlScanner.Scan(source, token).Tokens.Span;

        Assert.Equal(expected, XamlFormatter.IsSafe(source, [new TextEdit(6, source.Length - 6, replacement)], tokens, FormatterOptions.Default, false, token));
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

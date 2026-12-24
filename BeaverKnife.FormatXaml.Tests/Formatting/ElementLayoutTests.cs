namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class ElementLayoutTests
{
    private static readonly FormatterOptions IndentOnly = FormatterOptions.Default with { BreakElements = false, MaxBlankLines = null };

    private static readonly FormatterOptions BreakOnly = FormatterOptions.Default with { IndentElements = false, MaxBlankLines = null };

    private static readonly FormatterOptions BlankLinesOnly = FormatterOptions.Default with { IndentElements = false, BreakElements = false };

    private static readonly FormatterOptions NoCollapse = FormatterOptions.Default with { CollapseEmptyElements = CollapseEmptyElements.None };

    [Theory]
    [InlineData("<Grid>\n<Label />\n  <Label />\n</Grid>", "<Grid>\n    <Label />\n    <Label />\n</Grid>")]
    [InlineData("<A>\n<B>\n<C />\n</B>\n</A>", "<A>\n    <B>\n        <C />\n    </B>\n</A>")]
    [InlineData("<A>  \n\t\n\n<B />\n</A>", "<A>\n\n\n    <B />\n</A>")]
    [InlineData("<A>\r\n\r\n<B />\r\n  </A>", "<A>\r\n\r\n    <B />\r\n</A>")]
    [InlineData("<A>\n<B /> <C />\n</A>", "<A>\n    <B /> <C />\n</A>")]
    [InlineData("  \n<A />", "<A />")]
    [InlineData("<A />\n\n  \n", "<A />\n\n  \n")]
    [InlineData("<A>\n<!--\n  c\n-->\n<?pi x?>\n<![CDATA[\n  d]]>\n</A>", "<A>\n    <!--\n      c\n    -->\n    <?pi x?>\n    <![CDATA[\n  d]]>\n</A>")]
    [InlineData("<A>\n<Label>\n  Hello\n</Label>\n</A>", "<A>\n    <Label>\n  Hello\n</Label>\n</A>")]
    [InlineData("<A>\n<B xml:space=\"preserve\">\n<C />\n</B>\n</A>", "<A>\n    <B xml:space=\"preserve\">\n<C />\n</B>\n</A>")]
    [InlineData("<A>\n<TextBlock>\n<Run />\n</TextBlock>\n</A>", "<A>\n    <TextBlock>\n        <Run />\n    </TextBlock>\n</A>")]
    public void ElementLinesAreIndented(string source, string expected)
    {
        Assert.Equal(expected, Format(source, IndentOnly));
    }

    [Fact]
    public void CodeElementIsNotIndented()
    {
        const string source = "<A xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\">\n<x:Code>\n<![CDATA[ ]]>\n</x:Code>\n</A>";

        Assert.Equal(
            "<A xmlns:x=\"http://schemas.microsoft.com/winfx/2009/xaml\">\n    <x:Code>\n<![CDATA[ ]]>\n</x:Code>\n</A>",
            Format(source, IndentOnly));
    }

    [Fact]
    public void TabIndent()
    {
        Assert.Equal("<A>\n\t<B>\n\t\t<C />\n\t</B>\n</A>", Format("<A>\n  <B>\n    <C />\n  </B>\n</A>", IndentOnly with { IndentStyle = IndentStyle.Tab }));
    }

    [Theory]
    [InlineData("<Grid><Label Text=\"A\" /><Label Text=\"B\" /></Grid>", "<Grid>\n    <Label Text=\"A\" />\n    <Label Text=\"B\" />\n</Grid>")]
    [InlineData("<A>  <B />  </A>", "<A>\n    <B />\n</A>")]
    [InlineData("<A><B><C /></B></A>", "<A>\n    <B>\n        <C />\n    </B>\n</A>")]
    [InlineData("<Grid></Grid>", "<Grid></Grid>")]
    [InlineData("<Grid> </Grid>", "<Grid> </Grid>")]
    [InlineData("<Grid>\n</Grid>", "<Grid>\n</Grid>")]
    [InlineData("<A><Grid>\n  </Grid></A>", "<A>\n    <Grid>\n  </Grid>\n</A>")]
    [InlineData("<A>\n    <B /> <!-- c -->\n    <C></C><!-- d -->\n</A>", "<A>\n    <B /> <!-- c -->\n    <C></C><!-- d -->\n</A>")]
    [InlineData("<A><!-- c --><B /></A>", "<A>\n    <!-- c -->\n    <B />\n</A>")]
    [InlineData("<A><Label>Hello</Label></A>", "<A>\n    <Label>Hello</Label>\n</A>")]
    [InlineData("<Label>Hello<Bold /><Run /></Label>", "<Label>Hello<Bold /><Run /></Label>")]
    [InlineData("<S><![CDATA[a]]><!-- c --></S>", "<S><![CDATA[a]]><!-- c --></S>")]
    [InlineData("<TextBlock><Run Text=\"A\" /><Bold>B</Bold></TextBlock>", "<TextBlock><Run Text=\"A\" /><Bold>B</Bold></TextBlock>")]
    [InlineData("<StackPanel><TextBlock><Span><Run /><Run /></Span></TextBlock></StackPanel>", "<StackPanel>\n    <TextBlock><Span><Run /><Run /></Span></TextBlock>\n</StackPanel>")]
    [InlineData("<A xml:space=\"preserve\"><B /><C /></A>", "<A xml:space=\"preserve\"><B /><C /></A>")]
    [InlineData("<A xml:space=\" preserve\n\"><B /><C /></A>", "<A xml:space=\" preserve\n\"><B /><C /></A>")]
    [InlineData("<A><B xml:space=\"preserve\"><C /></B><D /></A>", "<A>\n    <B xml:space=\"preserve\"><C /></B>\n    <D />\n</A>")]
    [InlineData("<?xml version=\"1.0\"?><!-- c --><A />", "<?xml version=\"1.0\"?>\n<!-- c -->\n<A />")]
    [InlineData("<A>\r\n<B /><C />\r\n</A>", "<A>\r\n    <B />\r\n    <C />\r\n</A>")]
    [InlineData("<A><!-- c --></A>", "<A><!-- c --></A>")]
    [InlineData("<A><B><!-- c --><?pi x?></B><C><!-- c --><D /></C></A>", "<A>\n    <B><!-- c --><?pi x?></B>\n    <C>\n        <!-- c -->\n        <D />\n    </C>\n</A>")]
    [InlineData("<A> <!-- c --></A>", "<A>\n    <!-- c -->\n</A>")]
    [InlineData("<A><!-- c -->\n</A>", "<A>\n    <!-- c -->\n</A>")]
    public void ElementsAreBroken(string source, string expected)
    {
        Assert.Equal(expected, Format(source, NoCollapse));
    }

    [Theory]
    [InlineData("<A>\n<B>\n\n\n      </B>\n</A>", "<A>\n    <B>\n\n\n      </B>\n</A>")]
    [InlineData("<A><B> </B></A>", "<A>\n    <B> </B>\n</A>")]
    [InlineData("<A>\n<x:String x:Key=\"k\">\n<![CDATA[ b ]]>\n\n\n<!-- c -->\n  </x:String>\n</A>", "<A>\n    <x:String x:Key=\"k\">\n<![CDATA[ b ]]>\n\n\n<!-- c -->\n  </x:String>\n</A>")]
    [InlineData("<String>\n\n\n<!-- c --></String>", "<String>\n\n\n<!-- c --></String>")]
    [InlineData("<A>\n<Label>\n<![CDATA[ b ]]>\n</Label>\n</A>", "<A>\n    <Label>\n        <![CDATA[ b ]]>\n    </Label>\n</A>")]
    public void ContentWhitespaceIsKept(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<A><x:String> b</x:String></A>")]
    [InlineData("<A><x:String>\n  b</x:String></A>")]
    [InlineData("<A><x:String>&#32;b</x:String></A>")]
    [InlineData("<A><x:String><![CDATA[ b]]></x:String></A>")]
    [InlineData("<A><x:String><!-- c --> b</x:String></A>")]
    [InlineData("<A><A.P>1</A.P><String> b</String></A>")]
    public void StringsAreNotSeparatedFromParent(string source)
    {
        Assert.Equal(source, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<A><x:String>b </x:String><x:String></x:String></A>", "<A>\n    <x:String>b </x:String>\n    <x:String></x:String>\n</A>")]
    [InlineData("<A><x:String x:Key=\"k\"> b</x:String></A>", "<A>\n    <x:String x:Key=\"k\"> b</x:String>\n</A>")]
    [InlineData("<A><B><x:String> b</x:String></B></A>", "<A>\n    <B><x:String> b</x:String></B>\n</A>")]
    [InlineData("<A>\n<x:String> b</x:String>\n</A>", "<A>\n    <x:String> b</x:String>\n</A>")]
    [InlineData("<A><StringItem> b</StringItem></A>", "<A>\n    <StringItem> b</StringItem>\n</A>")]
    public void StringsAreBroken(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default));
    }

    [Fact]
    public void InlineElementsCanBeEmpty()
    {
        Assert.Equal(
            "<TextBlock>\n    <Run />\n    <Run />\n</TextBlock>",
            Format("<TextBlock><Run /><Run /></TextBlock>", FormatterOptions.Default with { InlineElements = [] }));
    }

    [Fact]
    public void InlineElementsAreMatchedByWrittenName()
    {
        Assert.Equal(
            "<A xmlns:local=\"l\">\n    <local:Text><B /><C /></local:Text>\n    <Text>\n        <B />\n    </Text>\n</A>",
            Format("<A xmlns:local=\"l\"><local:Text><B /><C /></local:Text><Text><B /></Text></A>", FormatterOptions.Default with { InlineElements = ["local:Text"] }));
    }

    [Theory]
    [InlineData("TextBlock")]
    [InlineData("AccessText")]
    [InlineData("ui:TextBlock")]
    public void InlineElementsWithoutPrefixMatchAnyPrefix(string name)
    {
        Assert.Equal(
            $"<A>\n    <{name}><Run Text=\"1\" /><Run Text=\"%\" /></{name}>\n</A>",
            Format($"<A><{name}><Run Text=\"1\" /><Run Text=\"%\" /></{name}></A>", FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<A><B /></A>", "<A>\n    <B />\n</A>")]
    [InlineData("<A>\n  <B /><C />\n</A>", "<A>\n  <B />\n    <C />\n</A>")]
    public void BreakWithoutIndent(string source, string expected)
    {
        Assert.Equal(expected, Format(source, BreakOnly));
    }

    [Theory]
    [InlineData(null, "<A>\n\n\n<B />\n</A>", "<A>\n\n\n    <B />\n</A>")]
    [InlineData(0, "<A>\n\n<B />\n</A>", "<A>\n    <B />\n</A>")]
    [InlineData(1, "<A>\n\n\n\n<B />\n\n</A>", "<A>\n\n    <B />\n\n</A>")]
    [InlineData(2, "<A>\n\n\n\n<B />\n</A>", "<A>\n\n\n    <B />\n</A>")]
    [InlineData(Int32.MaxValue, "<A>\n\n\n<B />\n</A>", "<A>\n\n\n    <B />\n</A>")]
    public void BlankLinesAreLimited(int? maxBlankLines, string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { MaxBlankLines = maxBlankLines }));
    }

    [Theory]
    [InlineData("<A>\n  \n\n   <B />\n</A>", "<A>\n\n   <B />\n</A>")]
    [InlineData("<A>\n  \n   <B />\n</A>", "<A>\n  \n   <B />\n</A>")]
    [InlineData("<A xml:space=\"preserve\">\n\n\n<B />\n</A>", "<A xml:space=\"preserve\">\n\n\n<B />\n</A>")]
    [InlineData("<A>\n\n\n<Label>\n\n\nx</Label>\n</A>", "<A>\n\n<Label>\n\n\nx</Label>\n</A>")]
    public void BlankLinesWithoutIndent(string source, string expected)
    {
        Assert.Equal(expected, Format(source, BlankLinesOnly));
    }

    [Theory]
    [InlineData(TrimBlankLines.None, "<A>\n\n    <B>\n\n        <C />\n\n        <C />\n\n    </B>\n\n</A>")]
    [InlineData(TrimBlankLines.Nested, "<A>\n\n    <B>\n        <C />\n\n        <C />\n    </B>\n\n</A>")]
    [InlineData(TrimBlankLines.All, "<A>\n    <B>\n        <C />\n\n        <C />\n    </B>\n</A>")]
    public void BlankLinesAreTrimmed(TrimBlankLines trimBlankLines, string expected)
    {
        const string source = "<A>\n\n\n<B>\n\n\n<C />\n\n\n<C />\n\n\n</B>\n\n\n</A>";

        Assert.Equal(expected, Format(source, FormatterOptions.Default with { TrimBlankLines = trimBlankLines }));
    }

    [Theory]
    [InlineData("<A>\n\n<!-- c -->\n\n<B />\n\n<!-- d -->\n\n</A>", "<A>\n    <!-- c -->\n\n    <B />\n\n    <!-- d -->\n</A>")]
    [InlineData("<A>\n\n<?pi x?>\n\n</A>", "<A>\n    <?pi x?>\n</A>")]
    [InlineData("<A>\n\n<![CDATA[x]]>\n\n</A>", "<A>\n    <![CDATA[x]]>\n</A>")]
    [InlineData("<A>\n\n<B><C /></B>\n\n</A>", "<A>\n    <B>\n        <C />\n    </B>\n</A>")]
    [InlineData("<A>\n\n<B></B>\n\n</A>", "<A>\n    <B />\n</A>")]
    [InlineData("<A>\n\n</A>", "<A>\n\n</A>")]
    [InlineData("<A>\n\n<B>\n\n</B>\n\n</A>", "<A>\n    <B>\n\n</B>\n</A>")]
    [InlineData("<A>\n\ntext\n\n</A>", "<A>\n\ntext\n\n</A>")]
    [InlineData("<A>\n\n<B />\n\ntext\n\n</A>", "<A>\n    <B />\n\ntext\n\n</A>")]
    [InlineData("<A> <!-- c -->\n\n<B />\n</A>", "<A>\n    <!-- c -->\n\n    <B />\n</A>")]
    [InlineData("<A>\n\n<TextBlock>\n\n<Run />\n\n<Run />\n\n</TextBlock>\n\n</A>", "<A>\n    <TextBlock>\n        <Run />\n\n        <Run />\n    </TextBlock>\n</A>")]
    [InlineData("<A xml:space=\"preserve\">\n\n<B />\n\n</A>", "<A xml:space=\"preserve\">\n\n<B />\n\n</A>")]
    [InlineData("<A>\n\n<B xml:space=\"preserve\">\n\n<C />\n\n</B>\n\n</A>", "<A>\n    <B xml:space=\"preserve\">\n\n<C />\n\n</B>\n</A>")]
    [InlineData("<?xml version=\"1.0\"?>\n\n<!-- c -->\n\n<A />\n\n", "<?xml version=\"1.0\"?>\n\n<!-- c -->\n\n<A />\n\n")]
    [InlineData("<A>\r\n\r\n<B />\r\n\r\n</A>", "<A>\r\n    <B />\r\n</A>")]
    public void BlankLinesNextToTagsAreTrimmed(string source, string expected)
    {
        Assert.Equal(expected, Format(source, FormatterOptions.Default with { MaxBlankLines = null, TrimBlankLines = TrimBlankLines.All }));
    }

    [Theory]
    [InlineData("<A>  \n \n   <B />\n\t\n </A>", "<A>\n   <B />\n </A>")]
    [InlineData("<A>  \n   <B />  \n </A>", "<A>  \n   <B />  \n </A>")]
    [InlineData("<A><B />\n\n\n      <C /></A>", "<A><B />\n\n\n      <C /></A>")]
    public void BlankLinesAreTrimmedWithoutLayout(string source, string expected)
    {
        Assert.Equal(expected, Format(source, BlankLinesOnly with { MaxBlankLines = null, TrimBlankLines = TrimBlankLines.All }));
    }

    [Fact]
    public void DisabledLayoutKeepsWhitespace()
    {
        const string source = "  <A><B />\n\n\n      <C /></A>";

        Assert.Equal(source, Format(source, BlankLinesOnly with { MaxBlankLines = null }));
    }

    [Theory]
    [InlineData(AttributeIndent.Align, "<Grid>\n    <Button A=\"1\"\n            B=\"2\"\n            C=\"3\" />\n</Grid>")]
    [InlineData(AttributeIndent.Indent, "<Grid>\n    <Button A=\"1\"\n        B=\"2\"\n        C=\"3\" />\n</Grid>")]
    public void AttributesFollowElementIndent(AttributeIndent indent, string expected)
    {
        Assert.Equal(expected, Format("<Grid><Button A=\"1\" B=\"2\" C=\"3\" /></Grid>", FormatterOptions.Default with { AttributeIndent = indent }));
    }

    [Fact]
    public void SortedAttributesFollowElementIndent()
    {
        var options = FormatterOptions.Default with { WrapMode = WrapMode.None, SortAttributes = true, AttributeGroups = ["Margin", "*"] };

        Assert.Equal("<Grid>\n    <Label Margin=\"1\" Text=\"t\" />\n</Grid>", Format("<Grid><Label Text=\"t\" Margin=\"1\" /></Grid>", options));
    }

    [Fact]
    public void EditsAreWhitespace()
    {
        const string source = "<A>\n\n\n<B><C /><D>text</D>\n  </B>   <E />\n</A>";

        var result = XamlFormatter.Format(source, FormatterOptions.Default, TestContext.Current.CancellationToken);

        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.NotEmpty(result.Edits);
        Assert.All(result.Edits, x => Assert.True(String.IsNullOrWhiteSpace(source.Substring(x.Offset, x.Length)) && String.IsNullOrWhiteSpace(x.Replacement)));
    }

    [Fact]
    public void InvalidOptionsThrow()
    {
        var token = TestContext.Current.CancellationToken;

        Assert.Throws<ArgumentOutOfRangeException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { MaxBlankLines = -1 }, token));
        Assert.Throws<ArgumentException>(() => XamlFormatter.Format("<Grid />", FormatterOptions.Default with { InlineElements = ["a b"] }, token));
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

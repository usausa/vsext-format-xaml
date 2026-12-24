namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

public sealed class SetterSortTests
{
    private static readonly FormatterOptions Options = FormatterOptions.Default with
    {
        WrapMode = WrapMode.None,
        AttributeGroups = ["Grid.Row, Grid.Column", "Width, Height", "Margin, Padding", "Background*", "*", "*:*"],
        SortSetters = true
    };

    private static readonly string[] Names =
    [
        "Opacity",
        "Grid.Column",
        "local:Badge.Text",
        "Padding",
        "TextElement.Foreground",
        "Width",
        "BackgroundColor",
        "Grid.Row",
        "x:Tag",
        "Margin",
        "Foreground",
        "Height",
        "Background"
    ];

    [Fact]
    public void SettersAreNotSortedByDefault()
    {
        var source = Wrap("Margin|Width");

        Assert.Equal(source, Format(source, Options with { SortSetters = false, SortAttributes = true }));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(5, false)]
    [InlineData(1, true)]
    [InlineData(4, true)]
    [InlineData(7, true)]
    [InlineData(12, true)]
    public void SettersFollowAttributes(int step, bool byName)
    {
        var options = Options with { SortAttributes = true, SortAttributesByName = byName, FirstLineAttributes = ["x:Tag", "Padding"] };
        var names = Enumerable.Range(0, Names.Length).Select(x => Names[(x * step) % Names.Length]).ToList();

        var element = Format("<Border " + String.Join(" ", names.Select(static x => $"{x}=\"1\"")) + " />", options with { SortAttributesByName = false });
        var style = Format(Wrap(String.Join("|", names)), options);

        var expected = GetTokens(element)[0].Attributes.Select(x => Text(element, x.Name));
        var actual = GetTokens(style).Where(static x => (x.Kind == XamlTokenKind.StartTag) && (x.Attributes.Length > 0)).Select(x => Text(style, x.Attributes[0].Value).Trim('"'));
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("Text|Opacity|FontSize")]
    [InlineData("BackgroundImage|Background|BackgroundColor")]
    [InlineData("local:Badge.Text|x:Tag|local:Badge.Color")]
    public void SettersOfSamePatternKeepOrder(string source)
    {
        Assert.Equal(Wrap(source), Format(Wrap(source), Options with { SortAttributes = true, SortAttributesByName = true }));
    }

    [Theory]
    [InlineData("<Setter Property=\"(Text)\" Value=\"1\" />|<Setter Property=\"(Grid.Row)\" Value=\"1\" />|<Setter Property=\" Width \" Value=\"1\" />", "1|2|0")]
    [InlineData("<Setter Value=\"1\" Property=\"Text\" />|<Setter Value=\"1\" Property='Width' />", "1|0")]
    [InlineData("<wpf:Setter Property=\"Text\" Value=\"1\" />|<wpf:Setter Property=\"Width\" Value=\"1\" />", "1|0")]
    [InlineData("<Setter Property=\"Text\">1</Setter>|<Setter Property=\"Width\">1</Setter>", "1|0")]
    [InlineData("<Setter Property=\"Label.Width\" Value=\"1\" />|<Setter Property=\"Margin\" Value=\"1\" />", "1|0")]
    [InlineData("<Setter Target=\"Icon.Text\" Value=\"1\" />|<Setter Target=\"Icon.(Grid.Row)\" Value=\"1\" />|<Setter Target=\"Icon.Width\" Value=\"1\" />", "1|2|0")]
    public void PropertyNamesAreRead(string source, string order)
    {
        var setters = source.Split('|');

        Assert.Equal(Wrap(String.Join("|", order.Split('|').Select(x => setters[x[0] - '0']))), Format(Wrap(source), Options));
    }

    [Theory]
    [InlineData("Text|<Setter Property=\"Width\">|    <Setter.Value>|        <A />|    </Setter.Value>|</Setter>|Margin", "Margin|Text|<Setter Property=\"Width\">|    <Setter.Value>|        <A />|    </Setter.Value>|</Setter>")]
    [InlineData("<Setter Property=\"Text\">|    <A />|</Setter>|<Setter Property=\"Width\">|    <B />|</Setter>|Opacity", "Opacity|<Setter Property=\"Width\">|    <B />|</Setter>|<Setter Property=\"Text\">|    <A />|</Setter>")]
    public void ElementValuesAreLast(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Options));
    }

    [Theory]
    [InlineData("<Setter TargetName=\"B\" Property=\"Width\" Value=\"1\" />|<Setter TargetName=\"A\" Property=\"Grid.Row\" Value=\"1\" />")]
    [InlineData("<Setter TargetName=\"A\" Property=\"Width\" Value=\"1\" />|Grid.Row")]
    [InlineData("<Setter Target=\"B.Width\" Value=\"1\" />|<Setter Target=\"A.(Grid.Row)\" Value=\"1\" />")]
    [InlineData("Width|<Setter Value=\"1\" />|Grid.Row")]
    [InlineData("Width|<Setter Property=\"\" Value=\"1\" />|Grid.Row")]
    [InlineData("Width|<Setter Target=\"Margin\" Value=\"1\" />|Grid.Row")]
    [InlineData("Width|<Setter Property=\"{x:Static A.B}\" Value=\"1\" />|Grid.Row")]
    [InlineData("Width|<Setter Property=\"Heigh&#116;\" Value=\"1\" />|Grid.Row")]
    [InlineData("Width|<EventSetter Event=\"Loaded\" Handler=\"OnLoaded\" />|Grid.Row")]
    [InlineData("Width|<Style.Triggers />|Grid.Row")]
    public void SettersOfDifferentTargetsKeepOrder(string source)
    {
        Assert.Equal(Wrap(source), Format(Wrap(source), Options));
    }

    [Fact]
    public void SettersOfSameTargetAreSorted()
    {
        Assert.Equal(
            Wrap("<Setter TargetName=\"B\" Property=\"Width\" Value=\"1\" />|<Setter TargetName=\"B\" Property=\"Text\" Value=\"1\" />|<Setter TargetName=\"A\" Property=\"Width\" Value=\"1\" />|<Setter TargetName=\"A\" Property=\"Text\" Value=\"1\" />|Width|Text"),
            Format(Wrap("<Setter TargetName=\"B\" Property=\"Text\" Value=\"1\" />|<Setter TargetName=\"B\" Property=\"Width\" Value=\"1\" />|<Setter TargetName=\"A\" Property=\"Text\" Value=\"1\" />|<Setter TargetName=\"A\" Property=\"Width\" Value=\"1\" />|Text|Width"), Options));
    }

    [Theory]
    [InlineData("<Setter Property=\"Label.Width\" Value=\"1\" />|<Setter Property=\"Width\" Value=\"2\" />")]
    [InlineData("<Setter Property=\"Label.Width\" />|<Setter Property=\"Width\" />")]
    [InlineData("<Setter Property=\"Label.Width\">1</Setter>|<Setter Property=\"Width\">2</Setter>")]
    [InlineData("<Setter Property=\"Label.Width\">|    <A />|</Setter>|<Setter Property=\"Width\" Value=\"2\" />")]
    [InlineData("<Setter Property=\"local:Label.Width\" Value=\"1\" />|<Setter Property=\"local:View.Width\" Value=\"2\" />")]
    [InlineData("<Setter Property=\"Width\u3000\" Value=\"1\" />|<Setter Property=\"Width\" Value=\"2\" />")]
    public void SettersOfSamePropertyKeepOrder(string source)
    {
        Assert.Equal(Wrap(source), Format(Wrap(source), Options with { AttributeGroups = ["Width, *:View.Width", "*", "*:*"] }));
    }

    [Theory]
    [InlineData("<Setter Property=\"Label.Width\" Value=\"1\" />|<Setter Property=\"Width\" Value=\"1\" />", "<Setter Property=\"Width\" Value=\"1\" />|<Setter Property=\"Label.Width\" Value=\"1\" />")]
    [InlineData("<Setter Property=\"local:Width\" Value=\"1\" />|<Setter Property=\"Width\" Value=\"2\" />", "<Setter Property=\"Width\" Value=\"2\" />|<Setter Property=\"local:Width\" Value=\"1\" />")]
    [InlineData("<Setter Property=\"Text\" Value=\"1\" />|<Setter Property=\"Text\" Value=\"2\" />|Width", "Width|<Setter Property=\"Text\" Value=\"1\" />|<Setter Property=\"Text\" Value=\"2\" />")]
    public void IndependentSettersAreSorted(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Options));
    }

    [Fact]
    public void SetterValuesAreComparedAfterFormatting()
    {
        const string first = "<Setter Property=\"Label.Margin\" Value=\"1, 2\" />";
        const string second = "<Setter Property=\"Margin\" Value=\"1,2\" />";

        Assert.Equal(Wrap($"{first}|{second}"), Format(Wrap($"{first}|{second}"), Options));
        Assert.Equal(
            Wrap($"{second}|{first.Replace(", ", ",", StringComparison.Ordinal)}"),
            Format(Wrap($"{first}|{second}"), Options with { ThicknessAttributes = ["Margin", "*.Margin"] }));
    }

    [Theory]
    [InlineData("Text|<!-- w1 -->|<!-- w2 -->|Width|Margin", "<!-- w1 -->|<!-- w2 -->|Width|Margin|Text")]
    [InlineData("Text|Width <!-- w -->|Margin", "Width <!-- w -->|Margin|Text")]
    [InlineData("<!-- t -->|Text|<!-- m -->|Margin|<!-- w -->|Width", "<!-- w -->|Width|<!-- m -->|Margin|<!-- t -->|Text")]
    [InlineData("<!-- t -->|Text|<!-- m -->|Margin|Width", "<!-- t -->|Text|Width|<!-- m -->|Margin")]
    [InlineData("<!-- t -->|Text|Margin|Width", "<!-- t -->|Text|Width|Margin")]
    [InlineData("<!-- t -->|Text||Margin|Width", "Width|Margin||<!-- t -->|Text")]
    [InlineData("Text|Width|<!-- end -->", "Width|Text|<!-- end -->")]
    public void CommentsMoveWithSetters(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Options));
    }

    [Fact]
    public void SettersOfAnyParentAreSorted()
    {
        Assert.Equal(
            """
            <VisualState x:Name="Normal">
                <VisualState.Setters>
                    <Setter Property="Width" Value="1" />
                    <Setter Property="Text" Value="1" />
                </VisualState.Setters>
            </VisualState>
            """.ReplaceLineEndings("\n"),
            Format("<VisualState x:Name=\"Normal\"><VisualState.Setters><Setter Property=\"Text\" Value=\"1\" /><Setter Property=\"Width\" Value=\"1\" /></VisualState.Setters></VisualState>", Options));
    }

    [Fact]
    public void SortRequiresGroups()
    {
        Assert.Throws<ArgumentException>(static () => XamlFormatter.Format("<Style />", FormatterOptions.Default with { SortSetters = true }, TestContext.Current.CancellationToken));
    }

    private static XamlToken[] GetTokens(string source) => XamlScanner.Scan(source, TestContext.Current.CancellationToken).Tokens.ToArray();

    private static string Text(string source, TextRange range) => source.Substring(range.Offset, range.Length);

    private static string Wrap(string children) =>
        "<Style>\n" +
        String.Concat(children.Split('|').Select(static x => x.Length == 0 ? "\n" : $"    {CreateSetter(x)}\n")) +
        "</Style>";

    private static string CreateSetter(string line)
    {
        if (!Char.IsLetter(line[0]))
        {
            return line;
        }

        var end = line.IndexOf(' ', StringComparison.Ordinal);
        return end < 0 ? $"<Setter Property=\"{line}\" Value=\"1\" />" : $"<Setter Property=\"{line[..end]}\" Value=\"1\" />{line[end..]}";
    }

    private static string Format(string source, FormatterOptions options)
    {
        var token = TestContext.Current.CancellationToken;
        var result = XamlFormatter.Format(source, options, token);
        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.True(TextEdits.IsValid(source, result.Edits));

        var output = TextEdits.Apply(source, result.Edits);
        var second = XamlFormatter.Format(output, options, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);
        return output;
    }
}

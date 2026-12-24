namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class GridChildrenTests
{
    private static readonly FormatterOptions Sort = FormatterOptions.Default with { SortGridChildren = true };

    [Fact]
    public void ChildrenAreNotSortedByDefault()
    {
        const string source = "<Grid RowDefinitions=\"*,*\">\n    <B Grid.Row=\"1\" />\n    <A Grid.Row=\"0\" />\n</Grid>";

        Assert.Equal(source, Format(source, FormatterOptions.Default));
    }

    [Theory]
    [InlineData("<B Grid.Row=\"1\" />|<A Grid.Row=\"0\" />", "<A Grid.Row=\"0\" />|<B Grid.Row=\"1\" />")]
    [InlineData("<B Grid.Row=\"1\" />|<A />", "<A />|<B Grid.Row=\"1\" />")]
    [InlineData("<B Grid.Column=\"1\" />|<A />", "<A />|<B Grid.Column=\"1\" />")]
    [InlineData("<C Grid.Row=\"1\" />|<B Grid.Column=\"2\" />|<A Grid.Column=\"1\" />", "<A Grid.Column=\"1\" />|<B Grid.Column=\"2\" />|<C Grid.Row=\"1\" />")]
    [InlineData("<A Grid.Row=\"1\" />|<A Grid.Row=\"2\" />|<A Grid.Row=\"0\" />", "<A Grid.Row=\"0\" />|<A Grid.Row=\"1\" />|<A Grid.Row=\"2\" />")]
    [InlineData("<B Grid.Row=\" 1 \" />|<A Grid.Row='0' />", "<A Grid.Row='0' />|<B Grid.Row=\" 1 \" />")]
    [InlineData("<c:B c:Grid.Row=\"1\" />|<c:A />", "<c:A />|<c:B c:Grid.Row=\"1\" />")]
    [InlineData("<A Grid.Row=\"1\" />|<B Grid.Row=\"1\" />|<C />", "<C />|<A Grid.Row=\"1\" />|<B Grid.Row=\"1\" />")]
    public void ChildrenAreSortedByRowAndColumn(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<List Grid.Row=\"1\" />|<Sheet Grid.Row=\"0\" Grid.RowSpan=\"3\" />")]
    [InlineData("<A />|<B Grid.Column=\"1\" />|<Line Grid.ColumnSpan=\"3\" />|<C Grid.Row=\"1\" />|<D Grid.Row=\"1\" Grid.Column=\"1\" />|<Line Grid.Row=\"1\" Grid.ColumnSpan=\"3\" />")]
    [InlineData("<A Grid.Row=\"5\" />|<B Grid.Row=\"3\" />")]
    [InlineData("<A Grid.Row=\"1\" />|<B Grid.Row=\"0\" Grid.RowSpan=\"2\" />|<C Grid.Row=\"0\" />")]
    public void OverlappingChildrenKeepOrder(string source)
    {
        Assert.Equal(Wrap(source), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<B Grid.Row=\"1\" Grid.ColumnSpan=\"2\" />|<A Grid.Row=\"0\" />")]
    [InlineData("<B Grid.Row=\"1\" />|<A Grid.Row=\"0\" Grid.ColumnSpan=\"2\" />")]
    [InlineData("<B Grid.Column=\"1\" Grid.RowSpan=\"2\" />|<A Grid.Column=\"0\" />")]
    [InlineData("<B Grid.Row=\"1\" Grid.Column=\"1\" Grid.RowSpan=\"2\" />|<A Grid.Row=\"0\" Grid.ColumnSpan=\"2\" />")]
    [InlineData("<B Grid.Row=\"2\" Grid.Column=\"1\" Grid.ColumnSpan=\"2\" />|<A Grid.Row=\"0\" Grid.Column=\"0\" Grid.RowSpan=\"2\" />")]
    public void SpannedChildrenKeepOrder(string source)
    {
        Assert.Equal(Wrap(source), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<C Grid.Row=\"2\" />|<B Grid.Row=\"1\" Grid.Column=\"1\" Grid.ColumnSpan=\"2\" />|<A />", "<A />|<B Grid.Row=\"1\" Grid.Column=\"1\" Grid.ColumnSpan=\"2\" />|<C Grid.Row=\"2\" />")]
    [InlineData("<B Grid.Row=\"2\" Grid.RowSpan=\"3\" Grid.ColumnSpan=\"1\" />|<A />", "<A />|<B Grid.Row=\"2\" Grid.RowSpan=\"3\" Grid.ColumnSpan=\"1\" />")]
    [InlineData("<B Grid.Row=\"1\" />|<A Grid.RowSpan=\"0\" />", "<A Grid.RowSpan=\"0\" />|<B Grid.Row=\"1\" />")]
    public void SeparateSpannedChildIsSorted(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<List Grid.Row=\"1\" />|<Head Grid.Row=\"0\" />|<Sheet Grid.Row=\"0\" Grid.RowSpan=\"3\" />", "<Head Grid.Row=\"0\" />|<List Grid.Row=\"1\" />|<Sheet Grid.Row=\"0\" Grid.RowSpan=\"3\" />")]
    [InlineData("<Back Grid.RowSpan=\"3\" />|<B Grid.Row=\"2\" />|<A Grid.Row=\"1\" />", "<Back Grid.RowSpan=\"3\" />|<A Grid.Row=\"1\" />|<B Grid.Row=\"2\" />")]
    public void OtherChildrenAreSortedAroundOverlaps(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<Grid>\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>")]
    [InlineData("<Grid RowDefinitions=\"*\">\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>")]
    [InlineData("<Grid RowDefinitions=\"*,*\">\n    <C Grid.Row=\"2\" />\n    <B Grid.Row=\"1\" />\n</Grid>")]
    [InlineData("<Grid RowDefinitions=\"{Binding Rows}\">\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>")]
    [InlineData("<Grid>\n    <Grid.RowDefinitions>\n        <RowDefinition />\n    </Grid.RowDefinitions>\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>")]
    [InlineData("<Grid>\n    <Grid.RowDefinitions>\n        <OnPlatform />\n    </Grid.RowDefinitions>\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>")]
    public void RowsOutsideDefinitionsAreNotSorted(string source)
    {
        Assert.Equal(source, Format(source, Sort));
    }

    [Theory]
    [InlineData("<Grid RowDefinitions=\"Auto *\">\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>", "<Grid RowDefinitions=\"Auto *\">\n    <A />\n    <B Grid.Row=\"1\" />\n</Grid>")]
    [InlineData(
        "<Grid>\n    <Grid.RowDefinitions>\n        <!-- r -->\n        <RowDefinition />\n        <RowDefinition></RowDefinition>\n    </Grid.RowDefinitions>\n    <B Grid.Row=\"1\" />\n    <A />\n</Grid>",
        "<Grid>\n    <Grid.RowDefinitions>\n        <!-- r -->\n        <RowDefinition />\n        <RowDefinition />\n    </Grid.RowDefinitions>\n    <A />\n    <B Grid.Row=\"1\" />\n</Grid>")]
    [InlineData(
        "<Grid>\n    <D Grid.Column=\"1\" />\n    <C />\n    <Grid.ColumnDefinitions>\n        <ColumnDefinition />\n        <ColumnDefinition />\n    </Grid.ColumnDefinitions>\n    <B Grid.Column=\"1\" />\n    <A />\n</Grid>",
        "<Grid>\n    <C />\n    <D Grid.Column=\"1\" />\n    <Grid.ColumnDefinitions>\n        <ColumnDefinition />\n        <ColumnDefinition />\n    </Grid.ColumnDefinitions>\n    <A />\n    <B Grid.Column=\"1\" />\n</Grid>")]
    public void DefinitionsAreCounted(string source, string expected)
    {
        Assert.Equal(expected, Format(source, Sort));
    }

    [Theory]
    [InlineData("<!-- b -->|<B Grid.Row=\"1\" />|<!-- a1 -->|<!-- a2 -->|<A />", "<!-- a1 -->|<!-- a2 -->|<A />|<!-- b -->|<B Grid.Row=\"1\" />")]
    [InlineData("<B Grid.Row=\"1\" /> <!-- b -->|<A /> <!-- a -->", "<A /> <!-- a -->|<B Grid.Row=\"1\" /> <!-- b -->")]
    [InlineData("<B Grid.Row=\"1\" />|<A />|<!-- end -->", "<A />|<B Grid.Row=\"1\" />|<!-- end -->")]
    [InlineData("<!-- p -->|<Grid.Background>Red</Grid.Background>|<B Grid.Row=\"1\" />|<A />", "<!-- p -->|<Grid.Background>Red</Grid.Background>|<A />|<B Grid.Row=\"1\" />")]
    public void CommentsMoveWithElements(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<B Grid.Row=\"2\" />|<!-- c -->|<A Grid.Row=\"1\" />|<A />", "<B Grid.Row=\"2\" />|<!-- c -->|<A Grid.Row=\"1\" />|<A />")]
    [InlineData("<!-- c -->|<A Grid.Column=\"1\" />|<C Grid.Row=\"1\" />|<B />", "<!-- c -->|<A Grid.Column=\"1\" />|<B />|<C Grid.Row=\"1\" />")]
    [InlineData("<C Grid.Row=\"2\" />|<B Grid.Row=\"1\" />|<!-- c -->|<A />|<A Grid.Column=\"2\" />|<A Grid.Column=\"1\" />", "<B Grid.Row=\"1\" />|<C Grid.Row=\"2\" />|<!-- c -->|<A />|<A Grid.Column=\"1\" />|<A Grid.Column=\"2\" />")]
    public void CommentsCoverFollowingElements(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("<!-- c -->|<C Grid.Row=\"1\" />|<C Grid.Row=\"1\" Grid.Column=\"1\" />||<!-- a -->|<B Grid.Column=\"1\" />|<A />", "<!-- a -->|<B Grid.Column=\"1\" />|<A />||<!-- c -->|<C Grid.Row=\"1\" />|<C Grid.Row=\"1\" Grid.Column=\"1\" />")]
    [InlineData("<C Grid.Row=\"2\" />|<A />||<B Grid.Row=\"1\" />", "<A />|<C Grid.Row=\"2\" />||<B Grid.Row=\"1\" />")]
    [InlineData("<C Grid.Row=\"2\" />||<Sheet Grid.RowSpan=\"3\" />||<A />", "<C Grid.Row=\"2\" />||<Sheet Grid.RowSpan=\"3\" />||<A />")]
    [InlineData("<C Grid.Row=\"2\" />|<Grid.Background />|<B Grid.Row=\"1\" />|<A />", "<C Grid.Row=\"2\" />|<Grid.Background />|<A />|<B Grid.Row=\"1\" />")]
    public void BlocksAreSortedByFirstElement(string source, string expected)
    {
        Assert.Equal(Wrap(expected), Format(Wrap(source), Sort));
    }

    [Theory]
    [InlineData("text|<B Grid.Row=\"1\" />|<A />")]
    [InlineData("<B Grid.Row=\"1\" />|<![CDATA[ ]]>|<A />")]
    [InlineData("<B Grid.Row=\"1\" />|<?pi x?>|<A />")]
    [InlineData("<B Grid.Row=\"{Binding Row}\" />|<A />")]
    [InlineData("<B Grid.Row=\"-1\" />|<C Grid.Row=\"1\" />|<A />")]
    [InlineData("<B>|<Grid.Row>1</Grid.Row>|</B>|<C Grid.Row=\"1\" />|<A />")]
    [InlineData("<B Grid.Row=\"1\">|<!-- @formatter:off -->|</B>|<A />")]
    public void UnclearChildrenAreNotSorted(string source)
    {
        var result = Format(Wrap(source), Sort);

        Assert.True(result.IndexOf("<B", StringComparison.Ordinal) < result.IndexOf("<A", StringComparison.Ordinal));
    }

    [Fact]
    public void PreservedGridIsNotSorted()
    {
        const string source = "<Grid xml:space=\"preserve\" RowDefinitions=\"*,*\"><B Grid.Row=\"1\" /><A /></Grid>";

        Assert.Equal(source, Format(source, Sort));
    }

    [Fact]
    public void ExcludedRangeMovesWithElement()
    {
        Assert.Equal(
            Wrap("<A />|<B Grid.Row=\"1\">|    <!-- @formatter:off -->|  <C   />|    <!-- @formatter:on -->|</B>"),
            Format(Wrap("<B Grid.Row=\"1\">|    <!-- @formatter:off -->|  <C   />|    <!-- @formatter:on -->|</B>|<A />"), Sort));
    }

    [Fact]
    public void NestedGridsAreSorted()
    {
        const string source = "<Grid RowDefinitions=\"*,*\"><Grid Grid.Row=\"1\" ColumnDefinitions=\"*,*\"><D Grid.Column=\"1\" /><C /></Grid><Grid ColumnDefinitions=\"*,*\"><B Grid.Column=\"1\" /><A /></Grid></Grid>";

        Assert.Equal(
            """
            <Grid RowDefinitions="*,*">
                <Grid ColumnDefinitions="*,*">
                    <A />
                    <B Grid.Column="1" />
                </Grid>
                <Grid Grid.Row="1" ColumnDefinitions="*,*">
                    <C />
                    <D Grid.Column="1" />
                </Grid>
            </Grid>
            """.ReplaceLineEndings("\n"),
            Format(source, Sort));
    }

    [Fact]
    public void OnlyMovedElementsAreReplaced()
    {
        const string source = "<Grid RowDefinitions=\"*,*,*,*\">\n    <A />\n    <C Grid.Row=\"2\" />\n    <B Grid.Row=\"1\">\n        <D />\n    </B>\n    <E Grid.Row=\"3\" />\n</Grid>";

        var edits = XamlFormatter.Format(source, Sort, TestContext.Current.CancellationToken).Edits;

        Assert.Equal(
            ["<C Grid.Row=\"2\" />\n    => ", "=> \n    <C Grid.Row=\"2\" />"],
            edits.Select(x => $"{source.Substring(x.Offset, x.Length)}=> {x.Replacement}"));
    }

    private static string Wrap(string children) =>
        "<Grid RowDefinitions=\"*,*,*\" ColumnDefinitions=\"*,*,*\">\n" +
        String.Concat(children.Split('|').Select(static x => x.Length == 0 ? "\n" : $"    {x}\n")) +
        "</Grid>";

    private static string Format(string source, FormatterOptions options)
    {
        var layout = options with { WrapMode = WrapMode.None };
        var token = TestContext.Current.CancellationToken;
        var result = XamlFormatter.Format(source, layout, token);
        Assert.Equal(FormatStatus.Success, result.Status);
        Assert.True(TextEdits.IsValid(source, result.Edits));

        var output = TextEdits.Apply(source, result.Edits);
        var second = XamlFormatter.Format(output, layout, token);
        Assert.Equal(FormatStatus.Success, second.Status);
        Assert.Empty(second.Edits);
        return output;
    }
}

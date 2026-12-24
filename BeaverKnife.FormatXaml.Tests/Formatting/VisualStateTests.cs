namespace BeaverKnife.FormatXaml.Core.Formatting;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class VisualStateTests
{
    private static readonly FormatterOptions Options = FormatterOptions.Default with { VisualStatesBeforeContent = true };

    private static readonly Dictionary<char, string> Lines = new()
    {
        ['V'] = "    <VisualStateManager.VisualStateGroups />\n",
        ['R'] = "    <Grid.Resources />\n",
        ['P'] = "    <Grid.Background />\n",
        ['Q'] = "    <Grid.Triggers />\n",
        ['A'] = "    <A />\n",
        ['B'] = "    <B />\n",
        ['c'] = "    <!-- c -->\n",
        ['_'] = "\n"
    };

    [Theory]
    [InlineData("ABV")]
    [InlineData("VPA")]
    public void VisualStatesAreNotMovedByDefault(string source)
    {
        Assert.Equal(Create(source), Format(Create(source), FormatterOptions.Default));
    }

    [Theory]
    [InlineData("V", "V")]
    [InlineData("VA", "VA")]
    [InlineData("AV", "VA")]
    [InlineData("ABV", "VAB")]
    [InlineData("AVB", "VAB")]
    [InlineData("PV", "PV")]
    [InlineData("VP", "PV")]
    [InlineData("VPA", "PVA")]
    [InlineData("VPQAB", "PQVAB")]
    [InlineData("PVQA", "PQVA")]
    [InlineData("PVA", "PVA")]
    [InlineData("PAV", "PVA")]
    [InlineData("RPABV", "RPVAB")]
    [InlineData("APV", "VAP")]
    [InlineData("PAQV", "PVAQ")]
    [InlineData("VRA", "RVA")]
    public void VisualStatesArePlacedBeforeContent(string source, string expected)
    {
        Assert.Equal(Create(expected), Format(Create(source), Options));
    }

    [Theory]
    [InlineData("AB_V", "V_AB")]
    [InlineData("P_ABV", "PV_AB")]
    [InlineData("PA_V", "PV_A")]
    [InlineData("P_A_V", "P_V_A")]
    [InlineData("PA_V_B", "PV_A_B")]
    [InlineData("V_PA", "PV_A")]
    [InlineData("VP_A", "PV_A")]
    [InlineData("V_P_A", "P_V_A")]
    [InlineData("V_P", "P_V")]
    public void BlankLinesAreKept(string source, string expected)
    {
        Assert.Equal(Create(expected), Format(Create(source), Options));
    }

    [Theory]
    [InlineData("AcV", "cVA")]
    [InlineData("cAV", "VcA")]
    [InlineData("cVPA", "PcVA")]
    [InlineData("VcPA", "cPVA")]
    [InlineData("PcAV", "PVcA")]
    [InlineData("Pc_AV", "PVc_A")]
    [InlineData("AVc", "VAc")]
    public void CommentsMoveWithElements(string source, string expected)
    {
        Assert.Equal(Create(expected), Format(Create(source), Options));
    }

    [Theory]
    [InlineData("ARV")]
    [InlineData("AcRV")]
    [InlineData("VPVA")]
    [InlineData("AVV")]
    [InlineData("c_AV")]
    [InlineData("Ac_V")]
    [InlineData("c_VPA")]
    [InlineData("Vc_PA")]
    public void UnclearVisualStatesAreNotMoved(string source)
    {
        Assert.Equal(Create(source), Format(Create(source), Options));
    }

    [Theory]
    [InlineData("<Grid>\n    <A />\n    text\n    <VisualStateManager.VisualStateGroups />\n</Grid>")]
    [InlineData("<TextBlock><Run /><VisualStateManager.VisualStateGroups /></TextBlock>")]
    [InlineData("<Grid xml:space=\"preserve\"><A /><VisualStateManager.VisualStateGroups /></Grid>")]
    [InlineData("<Grid>\n    <A />\n    <VisualStateManager.VisualStates />\n</Grid>")]
    public void OtherElementsAreNotMoved(string source)
    {
        Assert.Equal(source, Format(source, Options));
    }

    [Fact]
    public void CommentOnSameLineMovesWithVisualStates()
    {
        Assert.Equal(
            "<Grid>\n    <VisualStateManager.VisualStateGroups /> <!-- v -->\n    <A /> <!-- a -->\n</Grid>",
            Format("<Grid>\n    <A /> <!-- a -->\n    <VisualStateManager.VisualStateGroups /> <!-- v -->\n</Grid>", Options));
    }

    [Fact]
    public void NestedElementsArePlaced()
    {
        Assert.Equal(
            """
            <Page>
                <Grid>
                    <c:VisualStateManager.VisualStateGroups>
                        <VisualStateGroup x:Name="Common" />
                    </c:VisualStateManager.VisualStateGroups>
                    <Border>
                        <VisualStateManager.VisualStateGroups />
                        <A />
                    </Border>
                </Grid>
            </Page>
            """.ReplaceLineEndings("\n"),
            Format("<Page><Grid><Border><A /><VisualStateManager.VisualStateGroups /></Border><c:VisualStateManager.VisualStateGroups><VisualStateGroup x:Name=\"Common\" /></c:VisualStateManager.VisualStateGroups></Grid></Page>", Options));
    }

    [Fact]
    public void GridChildrenAreSortedAfterVisualStates()
    {
        Assert.Equal(
            "<Grid RowDefinitions=\"*,*\">\n    <Grid.Resources />\n    <VisualStateManager.VisualStateGroups />\n\n    <A />\n    <B Grid.Row=\"1\" />\n</Grid>",
            Format("<Grid RowDefinitions=\"*,*\">\n    <Grid.Resources />\n\n    <B Grid.Row=\"1\" />\n    <A />\n    <VisualStateManager.VisualStateGroups />\n</Grid>", Options with { SortGridChildren = true }));
    }

    [Fact]
    public void ElementsBeforeAndAfterVisualStatesAreSorted()
    {
        Assert.Equal(
            "<Grid RowDefinitions=\"*,*\">\n    <VisualStateManager.VisualStateGroups />\n    <A />\n    <B Grid.Row=\"1\" />\n</Grid>",
            Format("<Grid RowDefinitions=\"*,*\">\n    <B Grid.Row=\"1\" />\n    <VisualStateManager.VisualStateGroups />\n    <A />\n</Grid>", Options with { SortGridChildren = true }));
    }

    private static string Create(string children) => "<Grid>\n" + String.Concat(children.Select(static x => Lines[x])) + "</Grid>";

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

namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Options;

public sealed class ChildElementSortTests
{
    private const string Text = "<Setter Property=\"Text\" Value=\"1\" />";

    private const string Width = "<Setter Property=\"Width\" Value=\"1\" />";

    private const string VisualStates = "<VisualStateManager.VisualStateGroups />";

    private static readonly FormatterOptions Options = FormatterOptions.Default with
    {
        AttributeGroups = ["Width", "Margin", "*"],
        SortGridChildren = true,
        SortSetters = true,
        VisualStatesBeforeContent = true
    };

    [Theory]
    [InlineData("#region a")]
    [InlineData("#endregion")]
    [InlineData("#if DEBUG")]
    [InlineData("region a")]
    [InlineData("Region")]
    [InlineData("endregion")]
    [InlineData("end region")]
    [InlineData("ReSharper disable Xaml.StyleClassNotFound")]
    [InlineData("ReSharper restore Xaml.StyleClassNotFound")]
    [InlineData("@formatter:off")]
    [InlineData("@formatter:on")]
    public void ChildrenWithRangeCommentsKeepOrder(string comment)
    {
        var first = $"    <!-- {comment} -->\n";

        AssertUnchanged($"<Style>\n    {Text}\n{first}    {Width}\n</Style>");
        AssertUnchanged($"<Grid RowDefinitions=\"*,*\">\n{first}    <B Grid.Row=\"1\" />\n    <A />\n</Grid>");
        AssertUnchanged($"<Grid>\n    <A />\n    {VisualStates}\n{first}</Grid>");
    }

    [Theory]
    [InlineData("ReSharper disable once Xaml.StyleClassNotFound")]
    [InlineData("ReSharper")]
    [InlineData("regional")]
    [InlineData("endpoint")]
    [InlineData("end")]
    [InlineData("a #region")]
    public void OtherCommentsMoveWithElements(string comment)
    {
        Assert.Equal(
            $"<Style>\n    <!-- {comment} -->\n    {Width}\n    {Text}\n</Style>",
            Format($"<Style>\n    {Text}\n    <!-- {comment} -->\n    {Width}\n</Style>", Options));
    }

    [Theory]
    [InlineData("Text|Width|<!-- c -->||Opacity|Margin", "Width|Text|<!-- c -->||Margin|Opacity")]
    [InlineData("Text|Width||<!-- c -->||Opacity|Margin", "Width|Text||<!-- c -->||Margin|Opacity")]
    [InlineData("<!-- c -->||Text|Width", "<!-- c -->||Width|Text")]
    [InlineData("Text||<!-- c1 -->||<!-- c2 -->|Width", "Text||<!-- c1 -->||<!-- c2 -->|Width")]
    [InlineData("Text|Width||<!-- c -->", "Width|Text||<!-- c -->")]
    public void DetachedCommentsAreNotCrossed(string source, string expected)
    {
        Assert.Equal(CreateStyle(expected), Format(CreateStyle(source), Options));
    }

    [Theory]
    [InlineData("Text|Margin||Opacity|Width", "Width|Opacity||Margin|Text")]
    [InlineData("Text||Margin|Width||Opacity", "Width|Margin||Text||Opacity")]
    [InlineData("Text||Margin||Width", "Width||Margin||Text")]
    [InlineData("Margin|Text||Width|Opacity", "Width|Opacity||Margin|Text")]
    [InlineData("Width|Text||Margin|Opacity", "Width|Text||Margin|Opacity")]
    public void BlankLinesSeparateBlocks(string source, string expected)
    {
        Assert.Equal(CreateStyle(expected), Format(CreateStyle(source), Options));
    }

    [Fact]
    public void RemovedBlankLinesDoNotSeparateBlocks()
    {
        Assert.Equal(CreateStyle("Width|Margin|Text|Opacity"), Format(CreateStyle("Text|Margin||Opacity|Width"), Options with { MaxBlankLines = 0 }));
    }

    [Theory]
    [InlineData("\r\n")]
    [InlineData("\r")]
    public void LineBreaksAreRead(string lineBreak)
    {
        Assert.Equal(
            CreateStyle("Width|Text||Margin|Opacity").Replace("\n", lineBreak, StringComparison.Ordinal),
            Format(CreateStyle("Opacity|Margin||Text|Width").Replace("\n", lineBreak, StringComparison.Ordinal), Options));
    }

    [Theory]
    [InlineData("<Style>{0}{1}</Style>", "<Style>\n    {1}\n    {0}\n</Style>")]
    [InlineData("<Style>{0} <!-- t --> <!-- w -->{1}</Style>", "<Style>\n    <!-- w -->\n    {1}\n    {0} <!-- t -->\n</Style>")]
    [InlineData("<Grid>\n    <!-- t -->\n    {0}{2}\n</Grid>", "<Grid>\n    {2}\n    <!-- t -->\n    {0}\n</Grid>")]
    [InlineData("<Grid> <!-- t -->\n    {0}{2}\n</Grid>", "<Grid>\n    {2}\n    <!-- t -->\n    {0}\n</Grid>")]
    public void ChildrenOnOneLineAreSorted(string source, string expected)
    {
        Assert.Equal(
            String.Format(CultureInfo.InvariantCulture, expected, Text, Width, VisualStates),
            Format(String.Format(CultureInfo.InvariantCulture, source, Text, Width, VisualStates), Options));
    }

    [Theory]
    [InlineData("<Style>{0}{1}</Style>", "<Style>{1}{0}</Style>")]
    [InlineData("<Style>\n    {0} <!-- t1 --> <!-- t2 --> {1}\n</Style>", "<Style>\n    {1} {0} <!-- t1 --> <!-- t2 -->\n</Style>")]
    [InlineData("<Grid>\n    <!-- t -->\n    {0}{2}\n</Grid>", "<Grid>\n    <!-- t -->\n    {0}{2}\n</Grid>")]
    [InlineData("<Style>{0}\n    <!-- w -->\n    {1}\n</Style>", "<Style>{0}\n    <!-- w -->\n    {1}\n</Style>")]
    [InlineData("<Style>\n    {0}\n    <!-- w -->\n    {1}\n</Style>", "<Style>\n    <!-- w -->\n    {1}\n    {0}\n</Style>")]
    public void CommentsDoNotMoveToLinesOfOtherElements(string source, string expected)
    {
        Assert.Equal(
            String.Format(CultureInfo.InvariantCulture, expected, Text, Width, VisualStates),
            Format(String.Format(CultureInfo.InvariantCulture, source, Text, Width, VisualStates), Options with { BreakElements = false }));
    }

    [Theory]
    [InlineData(4096, true)]
    [InlineData(4097, false)]
    public void ManyChildrenAreNotSorted(int count, bool expected)
    {
        var lines = Enumerable.Repeat($"    {Text}\n", count - 1).ToList();

        Assert.Equal(
            "<Style>\n" + String.Concat(expected ? lines.Prepend($"    {Width}\n") : lines.Append($"    {Width}\n")) + "</Style>",
            Format("<Style>\n" + String.Concat(lines.Append($"    {Width}\n")) + "</Style>", Options));
    }

    [Fact]
    public void ExcludedElementsAreNotSorted()
    {
        AssertUnchanged($"<Style xml:space=\"preserve\">{Text}{Width}</Style>");
        AssertUnchanged($"<Style>\n    <!-- @formatter:off -->\n    {Text}\n    {Width}\n</Style>");
        AssertUnchanged($"<Page>\n    <!-- @formatter:off -->\n<Style>{Text}{Width}</Style>\n</Page>");
    }

    [Theory]
    [InlineData("Margin|Text|Opacity|Width", "Margin|Text|Opacity", 2)]
    [InlineData("Text|Width|Margin|Opacity", "Width|Margin|Opacity", 2)]
    [InlineData("Width|Text|Opacity|Margin", "Width|Text|Opacity", 2)]
    [InlineData("Width|Margin||Text|Opacity|Width", "Width|Margin|Text|Opacity", 2)]
    [InlineData("Text|Margin|Width", "Margin", 2)]
    [InlineData("Margin|<!-- c -->|Width|Text", "<!-- c -->|Width|Text", 2)]
    public void OnlyMovedElementsAreReplaced(string source, string kept, int count)
    {
        var text = CreateStyle(source);

        var edits = XamlFormatter.Format(text, Options, TestContext.Current.CancellationToken).Edits;

        Assert.Equal(count, edits.Count);
        foreach (var line in kept.Split('|').Select(static x => CreateLine(x).Trim()))
        {
            var offset = text.IndexOf(line, StringComparison.Ordinal);
            Assert.DoesNotContain(edits, x => (x.Offset < offset + line.Length) && (x.Offset + x.Length > offset));
        }
    }

    [Fact]
    public void NestedParentsAreReplacedSeparately()
    {
        const string source =
            "<Page>\n" +
            $"    <Style>\n        {Text}\n        {Width}\n        {Width}\n    </Style>\n" +
            $"    <Style>\n        {Width}\n        {Text}\n    </Style>\n" +
            $"    <Grid>\n        <Grid.Resources />\n        <A>\n            <B />\n            {VisualStates}\n        </A>\n        {VisualStates}\n    </Grid>\n" +
            "</Page>";

        var edits = XamlFormatter.Format(source, Options, TestContext.Current.CancellationToken).Edits;

        Assert.Equal(
            [
                $"{Text}\n        => ",
                $"=> \n        {Text}",
                $"=> {VisualStates}\n        ",
                "<B />\n            => ",
                "=> \n            <B />",
                $"\n        {VisualStates}=> "
            ],
            edits.Select(x => $"{source.Substring(x.Offset, x.Length)}=> {x.Replacement}"));
    }

    [Fact]
    public void ParentsBeforeMovedElementsAreSorted()
    {
        const string last = "    <A Grid.Row=\"2\" />\n";
        const string middle = "    <B Grid.Row=\"1\" />\n";

        Assert.Equal(
            $"<Grid RowDefinitions=\"*,*,*\">\n    <Style>\n        {Width}\n        {Text}\n    </Style>\n{middle}{last}</Grid>",
            Format($"<Grid RowDefinitions=\"*,*,*\">\n    <Style>\n        {Text}\n        {Width}\n    </Style>\n{last}{middle}</Grid>", Options));
    }

    private static void AssertUnchanged(string source) => Assert.Equal(source, Format(source, Options));

    private static string CreateStyle(string children) =>
        "<Style>\n" + String.Concat(children.Split('|').Select(CreateLine)) + "</Style>";

    private static string CreateLine(string child) => child switch
    {
        "" => "\n",
        ['<', ..] => $"    {child}\n",
        _ => $"    <Setter Property=\"{child}\" Value=\"1\" />\n"
    };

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

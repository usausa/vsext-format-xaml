namespace BeaverKnife.FormatXaml.Core.Formatting;

public sealed class TextEditsTests
{
    [Fact]
    public void ApplyReplacesFromOriginalPositions()
    {
        var edits = new[]
        {
            new TextEdit(0, 1, "AA"),
            new TextEdit(2, 0, "-"),
            new TextEdit(3, 2, string.Empty)
        };

        Assert.Equal("AAb-c", TextEdits.Apply("abcde", edits));
    }

    [Fact]
    public void ApplyWithoutEditsReturnsSource()
    {
        Assert.Equal("abc", TextEdits.Apply("abc", []));
    }

    [Fact]
    public void AdjacentEditsAreValid()
    {
        Assert.True(TextEdits.IsValid("abcd", [new TextEdit(0, 2, "x"), new TextEdit(2, 0, "y")]));
    }

    [Fact]
    public void OverlappingEditsAreInvalid()
    {
        Assert.False(TextEdits.IsValid("abcd", [new TextEdit(0, 2, "x"), new TextEdit(1, 1, "y")]));
    }

    [Fact]
    public void UnsortedEditsAreInvalid()
    {
        Assert.False(TextEdits.IsValid("abcd", [new TextEdit(2, 1, "x"), new TextEdit(0, 1, "y")]));
    }

    [Fact]
    public void InsertionsAtSameOffsetAreInvalid()
    {
        Assert.False(TextEdits.IsValid("abcd", [new TextEdit(1, 0, "x"), new TextEdit(1, 0, "y")]));
    }

    [Fact]
    public void OutOfRangeEditIsInvalid()
    {
        Assert.False(TextEdits.IsValid("abcd", [new TextEdit(3, 2, "x")]));
        Assert.False(TextEdits.IsValid("abcd", [new TextEdit(1, -1, "x")]));
    }

    [Fact]
    public void MergeKeepsEditsWithinLimit()
    {
        TextEdit[] edits = [new(0, 1, "x"), new(2, 1, "y")];

        Assert.Same(edits, TextEdits.Merge("abcd", edits, 2));
    }

    [Fact]
    public void MergeReducesEditCountWithSameResult()
    {
        const string source = "a b c d e f g";
        var edits = new[]
        {
            new TextEdit(1, 1, "--"),
            new TextEdit(3, 1, string.Empty),
            new TextEdit(5, 0, "+"),
            new TextEdit(7, 1, "  "),
            new TextEdit(11, 1, "_")
        };

        var merged = TextEdits.Merge(source, edits, 2);

        Assert.Equal(2, merged.Count);
        Assert.True(TextEdits.IsValid(source, merged));
        Assert.Equal(TextEdits.Apply(source, edits), TextEdits.Apply(source, merged));
    }

    [Fact]
    public void MergeRejectsInvalidLimit()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => TextEdits.Merge("abcd", [], 0));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("1,1,B", "")]
    [InlineData("", "2,1,C")]
    [InlineData("1,1,B", "4,1,E")]
    [InlineData("4,1,E", "1,1,B")]
    [InlineData("1,1,BBB", "2,1,-")]
    [InlineData("1,1,BBB", "1,1,-|3,1,+")]
    [InlineData("1,1,BBB", "0,2,-|3,2,+")]
    [InlineData("1,1,B|3,1,D|5,1,F", "0,6,-")]
    [InlineData("2,0,++", "2,1,-|3,1,-")]
    [InlineData("2,0,++", "4,1,-")]
    [InlineData("2,2,", "2,0,-")]
    [InlineData("2,2,", "1,2,-")]
    [InlineData("0,2,|3,1,", "0,0,-|1,1,+")]
    public void ComposeAppliesBothEdits(string first, string second)
    {
        const string source = "abcdefgh";

        AssertComposed(source, CreateEdits(first), CreateEdits(second));
    }

    [Fact]
    public void ComposeKeepsSeparateEdits()
    {
        List<TextEdit> first = [new(1, 0, "--"), new(3, 1, string.Empty), new(8, 1, "I")];

        var composed = TextEdits.Compose(first, TextEdits.Apply("abcdefghi", first), [new TextEdit(7, 1, "+")]);

        Assert.Equal([new TextEdit(1, 0, "--"), new TextEdit(3, 1, string.Empty), new TextEdit(6, 1, "+"), new TextEdit(8, 1, "I")], composed);
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 2)]
    public void ComposeAppliesAllCombinations(int firstCount, int secondCount)
    {
        const string source = "abcd";
        foreach (var first in GetEdits(source.Length, firstCount, [string.Empty, "AB"]))
        {
            foreach (var second in GetEdits(TextEdits.Apply(source, first).Length, secondCount, ["-"]))
            {
                AssertComposed(source, first, second);
            }
        }
    }

    [Fact]
    public void ApplyRejectsInvalidEdits()
    {
        Assert.Throws<ArgumentException>(() => TextEdits.Apply("abcd", [new TextEdit(5, 0, "x")]));
    }

    private static void AssertComposed(string source, List<TextEdit> first, List<TextEdit> second)
    {
        var text = TextEdits.Apply(source, first);

        var composed = TextEdits.Compose(first, text, second);

        Assert.True(TextEdits.IsValid(source, composed));
        Assert.Equal(TextEdits.Apply(text, second), TextEdits.Apply(source, composed));
    }

    private static List<TextEdit> CreateEdits(string edits) =>
        edits.Split('|', StringSplitOptions.RemoveEmptyEntries).Select(static x => new TextEdit(x[0] - '0', x[2] - '0', x[4..])).ToList();

    private static IEnumerable<List<TextEdit>> GetEdits(int length, int count, string[] replacements)
    {
        if (count == 0)
        {
            yield return [];
            yield break;
        }

        foreach (var edits in GetEdits(length, count - 1, replacements))
        {
            for (var offset = edits.Count == 0 ? 0 : edits[^1].Offset + Math.Max(edits[^1].Length, 1); offset <= length; offset++)
            {
                for (var size = 0; size <= length - offset; size++)
                {
                    foreach (var replacement in replacements)
                    {
                        yield return [.. edits, new TextEdit(offset, size, replacement)];
                    }
                }
            }
        }
    }
}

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

    [Fact]
    public void ApplyRejectsInvalidEdits()
    {
        Assert.Throws<ArgumentException>(() => TextEdits.Apply("abcd", [new TextEdit(5, 0, "x")]));
    }
}

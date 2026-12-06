namespace VSExtensions.FormatXaml.Core.Formatting;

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
    public void ApplyRejectsInvalidEdits()
    {
        Assert.Throws<ArgumentException>(() => TextEdits.Apply("abcd", [new TextEdit(5, 0, "x")]));
    }
}

namespace VSExtensions.FormatXaml.Core.Syntax;

public sealed class TextPositionTests
{
    [Theory]
    [InlineData("abc", 1, 1, 0)]
    [InlineData("abc", 1, 4, 3)]
    [InlineData("a\nbc", 2, 2, 3)]
    [InlineData("a\r\nbc", 2, 2, 4)]
    [InlineData("a\rbc", 2, 1, 2)]
    [InlineData("a\r\n\r\nb", 3, 1, 5)]
    public void LineAndColumnAreConvertedToOffset(string source, int line, int column, int expected)
    {
        Assert.Equal(expected, TextPosition.ToOffset(source, line, column));
    }

    [Theory]
    [InlineData("abc", 0, 1, 1)]
    [InlineData("abc", 3, 1, 4)]
    [InlineData("a\nbc", 3, 2, 2)]
    [InlineData("a\r\nbc", 4, 2, 2)]
    [InlineData("a\rbc", 2, 2, 1)]
    [InlineData("a\r\n\r\nb", 5, 3, 1)]
    public void OffsetIsConvertedToLineAndColumn(string source, int offset, int line, int column)
    {
        Assert.Equal((line, column), TextPosition.ToLineColumn(source, offset));
    }

    [Theory]
    [InlineData("abc", 0, 1)]
    [InlineData("abc", 1, 0)]
    [InlineData("abc", 2, 1)]
    [InlineData("abc", 1, 5)]
    public void InvalidPositionReturnsNull(string source, int line, int column)
    {
        Assert.Null(TextPosition.ToOffset(source, line, column));
    }
}

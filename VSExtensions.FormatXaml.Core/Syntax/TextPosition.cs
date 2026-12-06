namespace VSExtensions.FormatXaml.Core.Syntax;

public static class TextPosition
{
    public static (int Line, int Column) ToLineColumn(string source, int offset)
    {
        var line = 1;
        var lineStart = 0;
        var end = Math.Min(offset, source.Length);
        for (var i = 0; i < end; i++)
        {
            var c = source[i];
            if (c == '\r')
            {
                if ((i + 1 < end) && (source[i + 1] == '\n'))
                {
                    i++;
                }
            }
            else if (c != '\n')
            {
                continue;
            }

            line++;
            lineStart = i + 1;
        }

        return (line, end - lineStart + 1);
    }

    public static int? ToOffset(string source, int line, int column)
    {
        if ((line < 1) || (column < 1))
        {
            return null;
        }

        var lineStart = 0;
        var currentLine = 1;
        var i = 0;
        while ((currentLine < line) && (i < source.Length))
        {
            var c = source[i];
            i++;
            if (c == '\r')
            {
                if ((i < source.Length) && (source[i] == '\n'))
                {
                    i++;
                }
            }
            else if (c != '\n')
            {
                continue;
            }

            currentLine++;
            lineStart = i;
        }

        if (currentLine < line)
        {
            return null;
        }

        var offset = lineStart + column - 1;
        return offset <= source.Length ? offset : null;
    }
}

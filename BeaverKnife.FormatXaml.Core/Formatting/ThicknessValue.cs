namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Text;

internal static class ThicknessValue
{
    public static bool TryFormat(ReadOnlySpan<char> value, StringBuilder output)
    {
        output.Clear();
        var start = value.IndexOfAnyExcept(' ');
        if ((start < 0) || !value.Contains(','))
        {
            return false;
        }

        var end = value.LastIndexOfAnyExcept(' ') + 1;
        var body = value[start..end];
        output.Append(value[..start]);
        var first = true;
        foreach (var range in body.Split(','))
        {
            var item = body[range].Trim(' ');
            if (!IsNumber(item))
            {
                output.Clear();
                return false;
            }

            if (!first)
            {
                output.Append(',');
            }

            output.Append(item);
            first = false;
        }

        output.Append(value[end..]);
        return true;
    }

    private static bool IsNumber(ReadOnlySpan<char> text)
    {
        var i = (text.Length > 0) && (text[0] is '+' or '-') ? 1 : 0;
        var digits = SkipDigits(text, ref i);
        if ((i < text.Length) && (text[i] == '.'))
        {
            i++;
            digits += SkipDigits(text, ref i);
        }

        if (digits == 0)
        {
            return false;
        }

        if ((i < text.Length) && (text[i] is 'e' or 'E'))
        {
            i++;
            if ((i < text.Length) && (text[i] is '+' or '-'))
            {
                i++;
            }

            if (SkipDigits(text, ref i) == 0)
            {
                return false;
            }
        }

        while ((i < text.Length) && Char.IsAsciiLetter(text[i]))
        {
            i++;
        }

        return i == text.Length;
    }

    private static int SkipDigits(ReadOnlySpan<char> text, ref int index)
    {
        var start = index;
        while ((index < text.Length) && Char.IsAsciiDigit(text[index]))
        {
            index++;
        }

        return index - start;
    }
}

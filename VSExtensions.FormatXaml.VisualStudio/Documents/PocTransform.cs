namespace VSExtensions.FormatXaml.VisualStudio.Documents;

using System.Globalization;
using System.Text.RegularExpressions;

public static partial class PocTransform
{
    [GeneratedRegex(@"<!--\s*format-xaml-poc(?:\s+delay=(?<delay>\d{1,5}))?\s*-->", RegexOptions.CultureInvariant)]
    private static partial Regex MarkerRegex();

    public static bool TryGetDelay(string source, out int delay)
    {
        var match = MarkerRegex().Match(source);
        if (!match.Success)
        {
            delay = 0;
            return false;
        }

        var group = match.Groups["delay"];
        delay = group.Success ? Int32.Parse(group.Value, CultureInfo.InvariantCulture) : 0;
        return true;
    }

    public static IReadOnlyList<PocEdit> CreateEdits(string source)
    {
        var edits = new List<PocEdit>();
        var end = source.Length;
        var tail = source.Length;
        var last = source.Length - 1;
        while ((last >= 0) && Char.IsWhiteSpace(source[last]))
        {
            last--;
        }

        if (last >= 0)
        {
            end = last + 1;
            while ((end < source.Length) && ((source[end] == ' ') || (source[end] == '\t')))
            {
                end++;
            }

            tail = end;
            if ((tail < source.Length) && (source[tail] == '\r'))
            {
                tail++;
            }

            if ((tail < source.Length) && (source[tail] == '\n'))
            {
                tail++;
            }
        }

        var start = -1;
        for (var i = 0; i <= end; i++)
        {
            var c = i < end ? source[i] : '\n';
            if ((c == ' ') || (c == '\t'))
            {
                if (start < 0)
                {
                    start = i;
                }
            }
            else
            {
                if ((start >= 0) && ((c == '\r') || (c == '\n')))
                {
                    edits.Add(new PocEdit(start, i - start, string.Empty));
                }

                start = -1;
            }
        }

        if (tail < source.Length)
        {
            edits.Add(new PocEdit(tail, source.Length - tail, string.Empty));
        }

        return edits;
    }
}

public readonly record struct PocEdit(int Offset, int Length, string Replacement);

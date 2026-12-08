namespace BeaverKnife.FormatXaml.Core.Formatting;

internal static class LineBreak
{
    private const string Lf = "\n";

    private const string CrLf = "\r\n";

    private const string Cr = "\r";

    public static string Detect(string source)
    {
        var lf = new Counter(Lf);
        var crLf = new Counter(CrLf);
        var cr = new Counter(Cr);
        var span = source.AsSpan();
        var position = 0;
        while (true)
        {
            var found = span[position..].IndexOfAny('\r', '\n');
            if (found < 0)
            {
                break;
            }

            var index = position + found;
            if (span[index] == '\n')
            {
                lf.Add(index);
                position = index + 1;
            }
            else if ((index + 1 < span.Length) && (span[index + 1] == '\n'))
            {
                crLf.Add(index);
                position = index + 2;
            }
            else
            {
                cr.Add(index);
                position = index + 1;
            }
        }

        var selected = Select(Select(lf, crLf), cr);
        return selected.Count == 0 ? Lf : selected.Value;
    }

    private static Counter Select(Counter current, Counter candidate) =>
        (candidate.Count > current.Count) || ((candidate.Count == current.Count) && (candidate.First < current.First)) ? candidate : current;

    private struct Counter
    {
        public Counter(string value)
        {
            Value = value;
        }

        public string Value { get; }

        public int Count { get; private set; }

        public int First { get; private set; } = Int32.MaxValue;

        public void Add(int offset)
        {
            if (Count == 0)
            {
                First = offset;
            }

            Count++;
        }
    }
}

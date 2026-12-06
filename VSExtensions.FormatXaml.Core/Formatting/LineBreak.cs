namespace VSExtensions.FormatXaml.Core.Formatting;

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
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] == '\n')
            {
                lf.Add(i);
            }
            else if (source[i] == '\r')
            {
                if ((i + 1 < source.Length) && (source[i + 1] == '\n'))
                {
                    crLf.Add(i);
                    i++;
                }
                else
                {
                    cr.Add(i);
                }
            }
        }

        var selected = lf;
        foreach (var candidate in (Counter[])[crLf, cr])
        {
            if ((candidate.Count > selected.Count) ||
                ((candidate.Count == selected.Count) && (candidate.First < selected.First)))
            {
                selected = candidate;
            }
        }

        return selected.Count == 0 ? Lf : selected.Value;
    }

    private sealed class Counter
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

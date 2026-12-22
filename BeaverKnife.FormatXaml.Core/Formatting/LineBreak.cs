namespace BeaverKnife.FormatXaml.Core.Formatting;

using System.Runtime.InteropServices;
using System.Text;

using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Core.Syntax;

internal static class LineBreak
{
    public const string Lf = "\n";

    public const string CrLf = "\r\n";

    private const string Cr = "\r";

    private const int CancellationInterval = 1024;

    public static string? Get(EndOfLine? endOfLine) => endOfLine switch
    {
        EndOfLine.Lf => Lf,
        EndOfLine.CrLf => CrLf,
        _ => null
    };

    public static string Select(string source, EndOfLine? endOfLine, out bool mixed)
    {
        mixed = false;
        return Get(endOfLine) ?? Detect(source, out mixed);
    }

    public static string Detect(string source, out bool mixed)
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
        mixed = selected.Count != lf.Count + crLf.Count + cr.Count;
        return selected.Count == 0 ? Lf : selected.Value;
    }

    public static int IndexOfOther(ReadOnlySpan<char> text, string lineBreak, out int length)
    {
        var crLf = lineBreak.Length == CrLf.Length;
        var position = 0;
        while (true)
        {
            var found = crLf ? text[position..].IndexOfAny('\r', '\n') : text[position..].IndexOf('\r');
            if (found < 0)
            {
                length = 0;
                return -1;
            }

            var index = position + found;
            length = (text[index] == '\r') && (index + 1 < text.Length) && (text[index + 1] == '\n') ? 2 : 1;
            if (!crLf || (length == 1))
            {
                return index;
            }

            position = index + length;
        }
    }

    public static void AddFinalEdit(string source, ReadOnlySpan<XamlToken> tokens, bool insert, bool keepExisting, string lineBreak, List<TextEdit> edits)
    {
        var start = source.Length;
        if ((tokens.Length > 0) && (tokens[^1].Kind == XamlTokenKind.Text))
        {
            ref readonly var last = ref tokens[^1];
            if (last.IsProtected || !XmlWhitespace.IsWhitespace(source.AsSpan(last.Range.Offset, last.Range.Length)))
            {
                return;
            }

            start = last.Range.Offset;
        }

        var trailing = source.AsSpan(start);
        var replacement = !insert ? string.Empty : (keepExisting ? GetFirst(trailing) : null) ?? lineBreak;
        if (!trailing.SequenceEqual(replacement))
        {
            edits.Add(new TextEdit(start, trailing.Length, replacement));
        }
    }

    public static List<TextEdit>? Convert(string source, List<TextEdit> edits, string lineBreak, CancellationToken cancellationToken)
    {
        List<TextEdit>? result = null;
        string? unchanged = null;
        var position = 0;
        for (var i = 0; ; i++)
        {
            if ((i % CancellationInterval) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var end = i < edits.Count ? edits[i].Offset : source.Length;
            var gap = source.AsSpan(position, end - position);
            var offset = 0;
            while (true)
            {
                var index = IndexOfOther(gap[offset..], lineBreak, out var length);
                if (index < 0)
                {
                    break;
                }

                result ??= CreateList(edits, i);
                result.Add(new TextEdit(position + offset + index, length, lineBreak));
                offset += index + length;
            }

            if (i == edits.Count)
            {
                return result;
            }

            var edit = edits[i];
            var replacement = ReferenceEquals(edit.Replacement, unchanged) ? edit.Replacement : Convert(edit.Replacement, lineBreak);
            if (!ReferenceEquals(replacement, edit.Replacement))
            {
                result ??= CreateList(edits, i);
                result.Add(edit with { Replacement = replacement });
            }
            else
            {
                unchanged = replacement;
                result?.Add(edit);
            }

            position = edit.Offset + edit.Length;
        }
    }

    private static string Convert(string text, string lineBreak)
    {
        var index = IndexOfOther(text, lineBreak, out var length);
        if (index < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + lineBreak.Length);
        var position = 0;
        while (index >= 0)
        {
            builder.Append(text, position, index).Append(lineBreak);
            position += index + length;
            index = IndexOfOther(text.AsSpan(position), lineBreak, out length);
        }

        return builder.Append(text, position, text.Length - position).ToString();
    }

    private static List<TextEdit> CreateList(List<TextEdit> edits, int count)
    {
        var list = new List<TextEdit>(edits.Count + 16);
        list.AddRange(CollectionsMarshal.AsSpan(edits)[..count]);
        return list;
    }

    private static string? GetFirst(ReadOnlySpan<char> text)
    {
        var index = text.IndexOfAny('\r', '\n');
        if (index < 0)
        {
            return null;
        }

        if (text[index] == '\n')
        {
            return Lf;
        }

        return (index + 1 < text.Length) && (text[index + 1] == '\n') ? CrLf : Cr;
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

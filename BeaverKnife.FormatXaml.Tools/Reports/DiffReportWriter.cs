namespace BeaverKnife.FormatXaml.Tools.Reports;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;

internal static class DiffReportWriter
{
    private const int Context = 3;

    private const char ByteOrderMark = (char)0xFEFF;

    private const string NewLine = "\n";

    private const string NoNewLineMarker = "\\ No newline at end of file\n";

    public static void Write(TextWriter writer, CliResult result)
    {
        foreach (var file in result.Files)
        {
            if ((file.Status != FileStatus.NeedsFormatting) || (file.Source is null))
            {
                continue;
            }

            if (TextReportWriter.GetEncodingChange(file) is { } change)
            {
                writer.Write("encoding " + file.Path + ": " + change + NewLine);
            }

            var edits = GetEdits(file);
            if (edits.Count == 0)
            {
                continue;
            }

            writer.Write("--- a/" + file.Path + NewLine);
            writer.Write("+++ b/" + file.Path + NewLine);
            WriteHunks(writer, file.SourceEncoding == FileEncoding.Utf8Bom ? ByteOrderMark + file.Source : file.Source, edits);
        }
    }

    private static List<TextEdit> GetEdits(FileResult file)
    {
        var sourceBom = file.SourceEncoding == FileEncoding.Utf8Bom;
        var outputBom = file.OutputEncoding == FileEncoding.Utf8Bom;
        var shift = sourceBom ? 1 : 0;
        var edits = file.Edits.Select(x => x with { Offset = x.Offset + shift }).ToList();
        if (sourceBom && !outputBom)
        {
            edits.Insert(0, new TextEdit(0, 1, string.Empty));
        }
        else if (!sourceBom && outputBom)
        {
            if (edits is [{ Offset: 0 } first, ..])
            {
                edits[0] = first with { Replacement = ByteOrderMark + first.Replacement };
            }
            else
            {
                edits.Insert(0, new TextEdit(0, 0, ByteOrderMark.ToString()));
            }
        }

        return edits;
    }

    private static void WriteHunks(TextWriter writer, string source, IReadOnlyList<TextEdit> edits)
    {
        var lineStarts = GetLineStarts(source);
        var blocks = CreateBlocks(source, lineStarts, edits);
        var lineDelta = 0;
        var index = 0;
        while (index < blocks.Count)
        {
            var end = index + 1;
            while ((end < blocks.Count) && (blocks[end].OldStart - blocks[end - 1].OldEnd - 1 <= Context * 2))
            {
                end++;
            }

            var startLine = Math.Max(0, blocks[index].OldStart - Context);
            var endLine = Math.Min(lineStarts.Count - 1, blocks[end - 1].OldEnd + Context);
            var oldCount = endLine - startLine + 1;
            var newCount = oldCount;
            for (var i = index; i < end; i++)
            {
                newCount += blocks[i].NewLines.Count - (blocks[i].OldEnd - blocks[i].OldStart + 1);
            }

            writer.Write(String.Format(
                CultureInfo.InvariantCulture,
                "@@ -{0},{1} +{2},{3} @@{4}",
                startLine + 1,
                oldCount,
                startLine + 1 + lineDelta,
                newCount,
                NewLine));

            var line = startLine;
            for (var i = index; i < end; i++)
            {
                var block = blocks[i];
                for (; line < block.OldStart; line++)
                {
                    WriteLine(writer, ' ', GetLine(source, lineStarts, line));
                }

                for (; line <= block.OldEnd; line++)
                {
                    WriteLine(writer, '-', GetLine(source, lineStarts, line));
                }

                foreach (var newLine in block.NewLines)
                {
                    WriteLine(writer, '+', newLine);
                }
            }

            for (; line <= endLine; line++)
            {
                WriteLine(writer, ' ', GetLine(source, lineStarts, line));
            }

            lineDelta += newCount - oldCount;
            index = end;
        }
    }

    private static void WriteLine(TextWriter writer, char prefix, string line)
    {
        writer.Write(prefix);
        writer.Write(line);
        if ((line.Length == 0) || ((line[^1] != '\n') && (line[^1] != '\r')))
        {
            writer.Write(NewLine);
            writer.Write(NoNewLineMarker);
        }
    }

    private static List<Block> CreateBlocks(string source, List<int> lineStarts, IReadOnlyList<TextEdit> edits)
    {
        var ranges = new List<(int OldStart, int OldEnd, int First, int Last)>();
        for (var i = 0; i < edits.Count; i++)
        {
            var first = FindLine(lineStarts, edits[i].Offset);
            var last = FindLine(lineStarts, edits[i].Offset + edits[i].Length);
            if ((ranges.Count > 0) && (first <= ranges[^1].OldEnd))
            {
                ranges[^1] = (ranges[^1].OldStart, Math.Max(ranges[^1].OldEnd, last), ranges[^1].First, i);
            }
            else
            {
                ranges.Add((first, last, i, i));
            }
        }

        var blocks = new List<Block>(ranges.Count);
        foreach (var (oldStart, oldEnd, first, last) in ranges)
        {
            var startOffset = lineStarts[oldStart];
            var endOffset = GetLineEnd(source, lineStarts, oldEnd);
            var blockEdits = edits
                .Skip(first)
                .Take(last - first + 1)
                .Select(x => x with { Offset = x.Offset - startOffset })
                .ToList();
            var newLines = SplitLines(TextEdits.Apply(source[startOffset..endOffset], blockEdits));
            var start = oldStart;
            var end = oldEnd;
            while ((start <= end) && (newLines.Count > 0) && (GetLine(source, lineStarts, start) == newLines[0]))
            {
                start++;
                newLines.RemoveAt(0);
            }

            while ((start <= end) && (newLines.Count > 0) && (GetLine(source, lineStarts, end) == newLines[^1]))
            {
                end--;
                newLines.RemoveAt(newLines.Count - 1);
            }

            if ((start <= end) || (newLines.Count > 0))
            {
                blocks.Add(new Block(start, end, newLines));
            }
        }

        return blocks;
    }

    private static string GetLine(string source, List<int> lineStarts, int line) =>
        source[lineStarts[line]..GetLineEnd(source, lineStarts, line)];

    private static int GetLineEnd(string source, List<int> lineStarts, int line) =>
        line + 1 < lineStarts.Count ? lineStarts[line + 1] : source.Length;

    private static List<int> GetLineStarts(string source)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < source.Length; i++)
        {
            if (source[i] == '\r')
            {
                if ((i + 1 < source.Length) && (source[i + 1] == '\n'))
                {
                    i++;
                }

                starts.Add(i + 1);
            }
            else if (source[i] == '\n')
            {
                starts.Add(i + 1);
            }
        }

        if ((starts.Count > 1) && (starts[^1] == source.Length))
        {
            starts.RemoveAt(starts.Count - 1);
        }

        return starts;
    }

    private static int FindLine(List<int> lineStarts, int offset)
    {
        var index = lineStarts.BinarySearch(offset);
        return index >= 0 ? index : ~index - 1;
    }

    private static List<string> SplitLines(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if ((text[i] != '\r') && (text[i] != '\n'))
            {
                continue;
            }

            if ((text[i] == '\r') && (i + 1 < text.Length) && (text[i + 1] == '\n'))
            {
                i++;
            }

            lines.Add(text[start..(i + 1)]);
            start = i + 1;
        }

        if (start < text.Length)
        {
            lines.Add(text[start..]);
        }

        return lines;
    }

    private sealed record Block(int OldStart, int OldEnd, List<string> NewLines);
}

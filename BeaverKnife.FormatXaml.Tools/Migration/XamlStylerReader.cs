namespace BeaverKnife.FormatXaml.Tools.Migration;

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal static class XamlStylerReader
{
    public const int MaxFileSize = 1024 * 1024;

    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static IReadOnlyList<XamlStylerEntry>? Read(string path, string displayPath, List<Diagnostic> diagnostics)
    {
        byte[] bytes;
        try
        {
            if (new FileInfo(path).Length > MaxFileSize)
            {
                diagnostics.Add(CreateError(DiagnosticCodes.LimitExceeded, String.Format(CultureInfo.InvariantCulture, "The file exceeds {0} bytes.", MaxFileSize), displayPath, null));
                return null;
            }

            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(CreateError(DiagnosticCodes.IoError, ex.Message, displayPath, null));
            return null;
        }

        return Parse(bytes, displayPath, diagnostics);
    }

    public static IReadOnlyList<XamlStylerEntry>? Parse(ReadOnlySpan<byte> bytes, string displayPath, List<Diagnostic> diagnostics)
    {
        if (bytes.StartsWith(Encoding.UTF8.Preamble))
        {
            bytes = bytes[Encoding.UTF8.Preamble.Length..];
        }

        if (!Utf8.IsValid(bytes))
        {
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "The file is not UTF-8.", displayPath, null));
            return null;
        }

        var controls = new List<int>();
        var lineBreaks = new List<int>();
        var content = Escape(bytes, controls, lineBreaks);
        try
        {
            return ParseEntries(content, controls, lineBreaks, displayPath, diagnostics);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            var line = ex is JsonException { LineNumber: { } number } ? GetLine(content, GetLineOffset(content, (int)number), lineBreaks) : (int?)null;
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "The file is not valid JSON.", displayPath, line));
            return null;
        }
    }

    public static Diagnostic CreateError(string code, string message, string? path, int? line) =>
        new(code, DiagnosticSeverity.Error, message, null, null, null, null)
        {
            Location = path is null ? null : new DiagnosticLocation(path, line, null)
        };

    private static List<XamlStylerEntry>? ParseEntries(byte[] content, List<int> controls, List<int> lineBreaks, string displayPath, List<Diagnostic> diagnostics)
    {
        var reader = new Utf8JsonReader(content, ReaderOptions);
        if (!reader.Read() || (reader.TokenType != JsonTokenType.StartObject))
        {
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "The file must contain a JSON object.", displayPath, 1));
            return null;
        }

        var entries = new List<XamlStylerEntry>();
        while (reader.Read() && (reader.TokenType == JsonTokenType.PropertyName))
        {
            var key = reader.GetString()!;
            var line = GetLine(content, (int)reader.TokenStartIndex, lineBreaks);
            reader.Read();
            var start = (int)reader.TokenStartIndex;
            using var document = JsonDocument.ParseValue(ref reader);
            var end = (int)reader.BytesConsumed;
            entries.Add(new XamlStylerEntry(key, document.RootElement.Clone(), line, controls.Exists(x => (x >= start) && (x < end))));
        }

        if (reader.Read())
        {
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "Unexpected content after the JSON object.", displayPath, GetLine(content, (int)reader.TokenStartIndex, lineBreaks)));
            return null;
        }

        return entries;
    }

    private static byte[] Escape(ReadOnlySpan<byte> bytes, List<int> controls, List<int> lineBreaks)
    {
        var output = new List<byte>(bytes.Length);
        var inString = false;
        var escaped = false;
        var lineComment = false;
        var blockComment = false;
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            var next = i + 1 < bytes.Length ? bytes[i + 1] : (byte)0;
            if (lineComment)
            {
                lineComment = b != '\n';
            }
            else if (blockComment)
            {
                if ((b == '*') && (next == '/'))
                {
                    output.Add(b);
                    b = next;
                    i++;
                    blockComment = false;
                }
            }
            else if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (b == '\\')
                {
                    escaped = true;
                }
                else if (b == '"')
                {
                    inString = false;
                }
                else if (b < 0x20)
                {
                    controls.Add(output.Count);
                    if (b == '\n')
                    {
                        lineBreaks.Add(output.Count);
                    }

                    output.AddRange(Encoding.ASCII.GetBytes(String.Format(CultureInfo.InvariantCulture, "\\u{0:X4}", (int)b)));
                    continue;
                }
            }
            else if (b == '"')
            {
                inString = true;
            }
            else if ((b == '/') && (next == '/'))
            {
                lineComment = true;
            }
            else if ((b == '/') && (next == '*'))
            {
                output.Add(b);
                b = next;
                i++;
                blockComment = true;
            }

            output.Add(b);
        }

        return [.. output];
    }

    private static int GetLine(byte[] content, int offset, IEnumerable<int> lineBreaks) =>
        content.AsSpan(0, offset).Count((byte)'\n') + lineBreaks.Count(x => x < offset) + 1;

    private static int GetLineOffset(byte[] content, int line)
    {
        var offset = 0;
        for (var i = 0; (i < line) && (offset < content.Length); i++)
        {
            var index = content.AsSpan(offset).IndexOf((byte)'\n');
            if (index < 0)
            {
                return content.Length;
            }

            offset += index + 1;
        }

        return offset;
    }
}

namespace BeaverKnife.FormatXaml.Core.Configuration;

using System.Text;
using System.Text.Json;
using System.Text.Unicode;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal static class ConfigurationFileReader
{
    private static readonly JsonReaderOptions ReaderOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static string? Find(string filePath)
    {
        var directory = Path.GetDirectoryName(filePath);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory, ConfigurationKeys.FileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = Path.GetDirectoryName(directory);
        }

        return null;
    }

    public static IReadOnlyList<ConfigurationEntry> Read(string path, List<Diagnostic> diagnostics)
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            diagnostics.Add(CreateError(DiagnosticCodes.IoError, ex.Message, path, null));
            return [];
        }

        var content = bytes.AsSpan();
        if (content.StartsWith(Encoding.UTF8.Preamble))
        {
            content = content[Encoding.UTF8.Preamble.Length..];
        }

        try
        {
            return Parse(content, path, diagnostics);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            var line = ex is JsonException { LineNumber: { } number } ? (int)number + 1 : (int?)null;
            var message = Utf8.IsValid(content) ? "The configuration file is not valid JSON." : "The configuration file is not UTF-8.";
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, message, path, line));
            return [];
        }
    }

    public static Diagnostic CreateError(string code, string message, string? path, int? line)
    {
        return new Diagnostic(code, DiagnosticSeverity.Error, message, null, null, null, null)
        {
            Location = path is null ? null : new DiagnosticLocation(path, line, null)
        };
    }

    private static List<ConfigurationEntry> Parse(ReadOnlySpan<byte> content, string path, List<Diagnostic> diagnostics)
    {
        var entries = new List<ConfigurationEntry>();
        var reader = new Utf8JsonReader(content, ReaderOptions);
        if (!reader.Read() || (reader.TokenType != JsonTokenType.StartObject))
        {
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "The configuration file must contain a JSON object.", path, 1));
            return entries;
        }

        while (reader.Read() && (reader.TokenType == JsonTokenType.PropertyName))
        {
            var key = reader.GetString()!;
            var line = GetLine(content, reader.TokenStartIndex);
            reader.Read();
            entries.Add(ReadValue(ref reader, key, line));
        }

        if (reader.Read())
        {
            diagnostics.Add(CreateError(DiagnosticCodes.InvalidConfiguration, "Unexpected content after the JSON object.", path, GetLine(content, reader.TokenStartIndex)));
        }

        return entries;
    }

    private static ConfigurationEntry ReadValue(ref Utf8JsonReader reader, string key, int line)
    {
        switch (reader.TokenType)
        {
            case JsonTokenType.String:
                return new ConfigurationEntry(key, reader.TokenType, reader.GetString()!, null, line);
            case JsonTokenType.Number:
                return new ConfigurationEntry(key, reader.TokenType, Encoding.UTF8.GetString(reader.ValueSpan), null, line);
            case JsonTokenType.True:
                return new ConfigurationEntry(key, reader.TokenType, "true", null, line);
            case JsonTokenType.False:
                return new ConfigurationEntry(key, reader.TokenType, "false", null, line);
            case JsonTokenType.Null:
                return new ConfigurationEntry(key, reader.TokenType, "null", null, line);
            case JsonTokenType.StartArray:
                var items = new List<string>();
                var valid = true;
                while (reader.Read() && (reader.TokenType != JsonTokenType.EndArray))
                {
                    if (reader.TokenType == JsonTokenType.String)
                    {
                        items.Add(reader.GetString()!);
                    }
                    else
                    {
                        valid = false;
                        reader.Skip();
                    }
                }

                return valid ? new ConfigurationEntry(key, JsonTokenType.StartArray, FormatList(items), items, line) : new ConfigurationEntry(key, JsonTokenType.None, "[...]", null, line);
            default:
                reader.Skip();
                return new ConfigurationEntry(key, JsonTokenType.None, "{...}", null, line);
        }
    }

    public static string FormatList(IEnumerable<string> items) =>
        "[" + String.Join(", ", items.Select(static x => "\"" + x.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal) + "\"")) + "]";

    private static int GetLine(ReadOnlySpan<byte> content, long offset) =>
        content[..(int)offset].Count((byte)'\n') + 1;
}

namespace BeaverKnife.FormatXaml.Tools.Reports;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Syntax;
using BeaverKnife.FormatXaml.Tools.Files;

internal static class SarifReportWriter
{
    private const string SchemaUri = "https://json.schemastore.org/sarif-2.1.0.json";

    private const string InformationUri = "https://github.com/usausa/vsext-format-xaml";

    private const string SourceRoot = "%SRCROOT%";

    private const string FormattingRequiredMessage = "The file needs formatting.";

    private static readonly Dictionary<string, (string Name, string Description)> Descriptors = new(StringComparer.Ordinal)
    {
        [DiagnosticCodes.FormattingRequired] = (nameof(DiagnosticCodes.FormattingRequired), FormattingRequiredMessage),
        [DiagnosticCodes.InvalidStructure] = (nameof(DiagnosticCodes.InvalidStructure), "The XAML is not well-formed."),
        [DiagnosticCodes.UnsupportedInput] = (nameof(DiagnosticCodes.UnsupportedInput), "The XAML contains unsupported content."),
        [DiagnosticCodes.LimitExceeded] = (nameof(DiagnosticCodes.LimitExceeded), "The input exceeds a limit."),
        [DiagnosticCodes.UnsupportedEncoding] = (nameof(DiagnosticCodes.UnsupportedEncoding), "The encoding is not supported."),
        [DiagnosticCodes.InvalidConfiguration] = (nameof(DiagnosticCodes.InvalidConfiguration), "The configuration is invalid."),
        [DiagnosticCodes.IoError] = (nameof(DiagnosticCodes.IoError), "An I/O error occurred."),
        [DiagnosticCodes.Conflict] = (nameof(DiagnosticCodes.Conflict), "The file was changed by another process."),
        [DiagnosticCodes.NotWritable] = (nameof(DiagnosticCodes.NotWritable), "The file cannot be written."),
        [DiagnosticCodes.InvalidArgument] = (nameof(DiagnosticCodes.InvalidArgument), "The arguments are invalid."),
        [DiagnosticCodes.NoTarget] = (nameof(DiagnosticCodes.NoTarget), "The target is not found or is excluded."),
        [DiagnosticCodes.Canceled] = (nameof(DiagnosticCodes.Canceled), "The operation was canceled."),
        [DiagnosticCodes.Timeout] = (nameof(DiagnosticCodes.Timeout), "The operation timed out."),
        [DiagnosticCodes.InternalError] = (nameof(DiagnosticCodes.InternalError), "An internal error occurred.")
    };

    public static void Write(TextWriter writer, CliResult result, string currentDirectory, int exitCode, string toolVersion)
    {
        var results = result.Files.SelectMany(GetResults).Distinct().ToList();
        var notifications = result.Diagnostics.Select(static x => CreateEntry(x, null)).ToList();
        writer.WriteLine(JsonReportWriter.Build(json =>
        {
            json.WriteString("$schema", SchemaUri);
            json.WriteString("version", "2.1.0");
            json.WriteStartArray("runs");
            json.WriteStartObject();
            WriteTool(json, toolVersion, results, notifications);

            json.WriteStartArray("invocations");
            json.WriteStartObject();
            json.WriteBoolean("executionSuccessful", !result.HasErrors);
            json.WriteNumber("exitCode", exitCode);
            if (notifications.Count > 0)
            {
                json.WriteStartArray("toolExecutionNotifications");
                foreach (var entry in notifications)
                {
                    json.WriteStartObject();
                    json.WriteStartObject("descriptor");
                    json.WriteString("id", entry.Code);
                    json.WriteEndObject();
                    WriteEntry(json, entry, currentDirectory);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
            }

            json.WriteEndObject();
            json.WriteEndArray();

            json.WriteStartObject("originalUriBaseIds");
            json.WriteStartObject(SourceRoot);
            json.WriteString("uri", ToFileUri(ToDirectoryPath(currentDirectory)));
            json.WriteEndObject();
            json.WriteEndObject();

            if (result.Files.Count > 0)
            {
                json.WriteString("columnKind", "utf16CodeUnits");
                json.WriteStartArray("results");
                foreach (var entry in results)
                {
                    json.WriteStartObject();
                    json.WriteString("ruleId", entry.Code);
                    WriteEntry(json, entry, currentDirectory);
                    json.WriteEndObject();
                }

                json.WriteEndArray();
            }

            json.WriteEndObject();
            json.WriteEndArray();
        }));
    }

    private static IEnumerable<Entry> GetResults(FileResult file)
    {
        if (file.Status != FileStatus.NeedsFormatting)
        {
            return file.Diagnostics.Select(x => CreateEntry(x, file.Path));
        }

        var (line, column) = file.Edits.Count > 0 ? GetPosition(file.Source!, file.Edits[0]) : (1, 1);
        return [new Entry(DiagnosticCodes.FormattingRequired, DiagnosticSeverity.Warning, FormattingRequiredMessage, file.Path, line, column)];
    }

    private static (int Line, int Column) GetPosition(string source, TextEdit edit)
    {
        var offset = edit.Offset + source.AsSpan(edit.Offset, edit.Length).CommonPrefixLength(edit.Replacement);
        return TextPosition.ToLineColumn(source, offset);
    }

    private static Entry CreateEntry(Diagnostic diagnostic, string? path) =>
        diagnostic.Location is { } location
            ? new Entry(diagnostic.Code, diagnostic.Severity, diagnostic.Message, location.Path, location.Line, location.Column)
            : new Entry(diagnostic.Code, diagnostic.Severity, diagnostic.Message, path, diagnostic.Line, diagnostic.Column);

    private static void WriteTool(Utf8JsonWriter json, string toolVersion, IEnumerable<Entry> results, List<Entry> notifications)
    {
        json.WriteStartObject("tool");
        json.WriteStartObject("driver");
        json.WriteString("name", "format-xaml");
        json.WriteString("version", toolVersion);
        json.WriteString("semanticVersion", toolVersion);
        json.WriteString("informationUri", InformationUri);
        WriteDescriptors(json, "rules", results);
        if (notifications.Count > 0)
        {
            WriteDescriptors(json, "notifications", notifications);
        }

        json.WriteEndObject();
        json.WriteEndObject();
    }

    private static void WriteDescriptors(Utf8JsonWriter json, string name, IEnumerable<Entry> entries)
    {
        json.WriteStartArray(name);
        foreach (var code in entries.Select(static x => x.Code).Distinct().Order(StringComparer.Ordinal))
        {
            json.WriteStartObject();
            json.WriteString("id", code);
            if (Descriptors.TryGetValue(code, out var descriptor))
            {
                json.WriteString("name", descriptor.Name);
                json.WriteStartObject("shortDescription");
                json.WriteString("text", descriptor.Description);
                json.WriteEndObject();
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteEntry(Utf8JsonWriter json, Entry entry, string currentDirectory)
    {
        json.WriteString("level", ToLevel(entry.Severity));
        json.WriteStartObject("message");
        json.WriteString("text", entry.Message);
        json.WriteEndObject();
        if (entry.Path is null)
        {
            return;
        }

        json.WriteStartArray("locations");
        json.WriteStartObject();
        json.WriteStartObject("physicalLocation");
        WriteArtifactLocation(json, entry.Path, currentDirectory);
        if (entry.Line is { } line)
        {
            json.WriteStartObject("region");
            json.WriteNumber("startLine", line);
            if (entry.Column is { } column)
            {
                json.WriteNumber("startColumn", column);
            }

            json.WriteEndObject();
        }

        json.WriteEndObject();
        json.WriteEndObject();
        json.WriteEndArray();
    }

    private static void WriteArtifactLocation(Utf8JsonWriter json, string path, string currentDirectory)
    {
        var display = PathDisplay.ToDisplay(Path.GetFullPath(path, currentDirectory), currentDirectory);
        json.WriteStartObject("artifactLocation");
        if (Path.IsPathRooted(display))
        {
            json.WriteString("uri", ToFileUri(display));
        }
        else
        {
            json.WriteString("uri", String.Join('/', display.Split('/').Select(Uri.EscapeDataString)));
            json.WriteString("uriBaseId", SourceRoot);
        }

        json.WriteEndObject();
    }

    private static string ToDirectoryPath(string path)
    {
        var text = path.Replace(Path.DirectorySeparatorChar, '/');
        return text.EndsWith('/') ? text : text + "/";
    }

    private static string ToFileUri(string path)
    {
        var text = String.Join('/', path.Split('/').Select(static (x, i) => (i == 0) && x.EndsWith(':') ? x : Uri.EscapeDataString(x)));
        return text.StartsWith("//", StringComparison.Ordinal) ? "file:" + text : text.StartsWith('/') ? "file://" + text : "file:///" + text;
    }

    private static string ToLevel(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "note",
        DiagnosticSeverity.Warning => "warning",
        _ => "error"
    };

    private sealed record Entry(string Code, DiagnosticSeverity Severity, string Message, string? Path, int? Line, int? Column);
}

namespace BeaverKnife.FormatXaml.Tools.Reports;

using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Options;
using BeaverKnife.FormatXaml.Tools.Migration;

internal static class JsonReportWriter
{
    private const int SchemaVersion = 1;

    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static void Write(TextWriter writer, CliResult result, string toolVersion)
    {
        writer.WriteLine(Build(json =>
        {
            WriteHeader(json, toolVersion, result.Command);
            json.WriteStartArray("files");
            foreach (var file in result.Files)
            {
                WriteFile(json, file);
            }

            json.WriteEndArray();
            WriteDiagnostics(json, result.Diagnostics);

            json.WriteStartObject("summary");
            json.WriteNumber("files", result.Files.Count);
            json.WriteNumber("unchanged", result.Count(FileStatus.Unchanged));
            json.WriteNumber("needsFormatting", result.Count(FileStatus.NeedsFormatting));
            json.WriteNumber("formatted", result.Count(FileStatus.Formatted));
            json.WriteNumber("errors", result.Count(FileStatus.Error));
            json.WriteEndObject();
        }));
    }

    public static void WriteConfiguration(TextWriter writer, string? path, ResolvedConfiguration? configuration, IReadOnlyList<Diagnostic> diagnostics, string toolVersion)
    {
        writer.WriteLine(Build(json =>
        {
            WriteHeader(json, toolVersion, "config show");
            WriteNullableString(json, "path", path);
            WriteNullableString(json, "configurationPath", configuration?.ConfigurationPath);
            json.WriteBoolean("excluded", configuration?.IsExcluded ?? false);
            json.WriteStartArray("values");
            foreach (var value in configuration?.Values ?? [])
            {
                json.WriteStartObject();
                json.WriteString("key", value.Key);
                WriteValue(json, value);
                json.WriteString("origin", ToName(value.Origin));
                WriteNullableString(json, "path", value.Path);
                WriteNullableNumber(json, "line", value.Line);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            WriteDiagnostics(json, diagnostics);
        }));
    }

    public static void WriteMigration(TextWriter writer, string? source, string? output, MigrationResult? result, IReadOnlyList<Diagnostic> diagnostics, string toolVersion)
    {
        writer.WriteLine(Build(json =>
        {
            WriteHeader(json, toolVersion, "config migrate");
            WriteNullableString(json, "source", source);
            WriteNullableString(json, "output", output);
            json.WriteStartArray("items");
            foreach (var item in result?.Items ?? [])
            {
                json.WriteStartObject();
                json.WriteString("key", item.Key);
                json.WriteString("value", item.Value);
                WriteNullableNumber(json, "line", item.Line);
                json.WriteString("status", ToName(item.Status));
                WriteNullableString(json, "target", item.Target);
                WriteNullableString(json, "message", item.Message);
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WritePropertyName("configuration");
            if (result?.Configuration is { } configuration)
            {
                ConfigurationJsonWriter.Write(json, configuration);
            }
            else
            {
                json.WriteNullValue();
            }

            WriteDiagnostics(json, diagnostics);
        }));
    }

    public static string ToName(MigrationStatus status) => status switch
    {
        MigrationStatus.Converted => "converted",
        MigrationStatus.Approximate => "approximate",
        MigrationStatus.Unsupported => "unsupported",
        MigrationStatus.Ignored => "ignored",
        _ => "unknown"
    };

    public static string Build(Action<Utf8JsonWriter> write)
    {
        var buffer = new ArrayBufferWriter<byte>();
        using (var json = new Utf8JsonWriter(buffer, WriterOptions))
        {
            json.WriteStartObject();
            write(json);
            json.WriteEndObject();
        }

        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }

    private static void WriteHeader(Utf8JsonWriter json, string toolVersion, string command)
    {
        json.WriteNumber("schemaVersion", SchemaVersion);
        json.WriteString("toolVersion", toolVersion);
        json.WriteString("command", command);
    }

    private static void WriteFile(Utf8JsonWriter json, FileResult file)
    {
        json.WriteStartObject();
        json.WriteString("path", file.Path);
        json.WriteString("status", ToName(file.Status));
        WriteNullableString(json, "sourceTextHash", file.SourceTextHash);
        WriteNullableString(json, "sourceEncoding", ToName(file.SourceEncoding));
        WriteNullableString(json, "outputEncoding", ToName(file.OutputEncoding));
        WriteDiagnostics(json, file.Diagnostics);
        json.WriteStartArray("edits");
        foreach (var edit in file.Edits)
        {
            json.WriteStartObject();
            json.WriteNumber("offset", edit.Offset);
            json.WriteNumber("length", edit.Length);
            json.WriteString("replacement", edit.Replacement);
            json.WriteEndObject();
        }

        json.WriteEndArray();
        json.WriteEndObject();
    }

    private static void WriteDiagnostics(Utf8JsonWriter json, IEnumerable<Diagnostic> diagnostics)
    {
        json.WriteStartArray("diagnostics");
        foreach (var diagnostic in diagnostics)
        {
            json.WriteStartObject();
            json.WriteString("code", diagnostic.Code);
            json.WriteString("severity", ToName(diagnostic.Severity));
            json.WriteString("message", diagnostic.Message);
            WriteNullableNumber(json, "line", diagnostic.Line);
            WriteNullableNumber(json, "column", diagnostic.Column);
            WriteNullableNumber(json, "offset", diagnostic.Offset);
            WriteNullableNumber(json, "length", diagnostic.Length);
            if (diagnostic.Location is { } location)
            {
                json.WriteStartObject("location");
                json.WriteString("path", location.Path);
                WriteNullableNumber(json, "line", location.Line);
                WriteNullableNumber(json, "column", location.Column);
                json.WriteEndObject();
            }

            json.WriteEndObject();
        }

        json.WriteEndArray();
    }

    private static void WriteValue(Utf8JsonWriter json, ResolvedValue value)
    {
        json.WritePropertyName("value");
        switch (value.Kind)
        {
            case OptionValueKind.Number:
                json.WriteRawValue(value.Value);
                break;
            case OptionValueKind.Boolean:
                json.WriteBooleanValue(value.Value == "true");
                break;
            case OptionValueKind.Null:
                json.WriteNullValue();
                break;
            case OptionValueKind.List:
                json.WriteStartArray();
                foreach (var item in value.Items ?? [])
                {
                    json.WriteStringValue(item);
                }

                json.WriteEndArray();
                break;
            default:
                json.WriteStringValue(value.Value);
                break;
        }
    }

    private static void WriteNullableString(Utf8JsonWriter json, string name, string? value)
    {
        if (value is null)
        {
            json.WriteNull(name);
        }
        else
        {
            json.WriteString(name, value);
        }
    }

    private static void WriteNullableNumber(Utf8JsonWriter json, string name, int? value)
    {
        if (value is { } number)
        {
            json.WriteNumber(name, number);
        }
        else
        {
            json.WriteNull(name);
        }
    }

    private static string ToName(FileStatus status) => status switch
    {
        FileStatus.NeedsFormatting => "needs_formatting",
        FileStatus.Formatted => "formatted",
        FileStatus.Error => "error",
        _ => "unchanged"
    };

    public static string? ToName(FileEncoding? encoding) => encoding switch
    {
        FileEncoding.Utf8 => "utf-8",
        FileEncoding.Utf8Bom => "utf-8-bom",
        FileEncoding.Utf16Le => "utf-16le",
        FileEncoding.Utf16Be => "utf-16be",
        _ => null
    };

    public static string ToName(DiagnosticSeverity severity) => severity switch
    {
        DiagnosticSeverity.Info => "info",
        DiagnosticSeverity.Warning => "warning",
        _ => "error"
    };

    private static string ToName(OptionOrigin origin) => origin == OptionOrigin.File ? "file" : "default";
}

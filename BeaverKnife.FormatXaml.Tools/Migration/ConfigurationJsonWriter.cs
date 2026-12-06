namespace BeaverKnife.FormatXaml.Tools.Migration;

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

internal static class ConfigurationJsonWriter
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string ToText(IReadOnlyList<KeyValuePair<string, object?>> configuration)
    {
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, WriterOptions))
        {
            Write(json, configuration);
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + Environment.NewLine;
    }

    public static void Write(Utf8JsonWriter json, IReadOnlyList<KeyValuePair<string, object?>> configuration)
    {
        json.WriteStartObject();
        foreach (var (key, value) in configuration)
        {
            json.WritePropertyName(key);
            switch (value)
            {
                case bool b:
                    json.WriteBooleanValue(b);
                    break;
                case int i:
                    json.WriteNumberValue(i);
                    break;
                case string text:
                    json.WriteStringValue(text);
                    break;
                case IEnumerable<string> items:
                    json.WriteStartArray();
                    foreach (var item in items)
                    {
                        json.WriteStringValue(item);
                    }

                    json.WriteEndArray();
                    break;
                default:
                    json.WriteNullValue();
                    break;
            }
        }

        json.WriteEndObject();
    }
}

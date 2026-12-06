namespace BeaverKnife.FormatXaml.Tools.Migration;

using System.Text.Json;

internal sealed record XamlStylerEntry(string Key, JsonElement Value, int Line, bool HasRawControlCharacter);

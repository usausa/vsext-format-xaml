namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using System.Text.Json;

using Microsoft.VisualStudio.Extensibility;

internal static class ClientContextExtensions
{
    public static string? GetText(this IClientContext context, string key) =>
        context.TryGetValue(key, out var value) && (value is not null) ? JsonSerializer.Deserialize<string>(value) : null;
}

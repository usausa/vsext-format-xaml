namespace BeaverKnife.FormatXaml.Tools.Migration;

internal sealed record MigrationItem(string Key, string Value, int? Line, MigrationStatus Status, string? Target, string? Message);

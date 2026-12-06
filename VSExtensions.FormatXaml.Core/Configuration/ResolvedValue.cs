namespace VSExtensions.FormatXaml.Core.Configuration;

public sealed record ResolvedValue(string Key, string Value, OptionOrigin Origin, string? Path, int? Line);

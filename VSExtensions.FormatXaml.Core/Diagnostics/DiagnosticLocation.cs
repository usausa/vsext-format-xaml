namespace VSExtensions.FormatXaml.Core.Diagnostics;

public sealed record DiagnosticLocation(string Path, int? Line, int? Column);

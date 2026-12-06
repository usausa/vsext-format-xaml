namespace VSExtensions.FormatXaml.Core.Configuration;

using VSExtensions.FormatXaml.Core.Diagnostics;
using VSExtensions.FormatXaml.Core.Options;

public sealed record ResolvedConfiguration(
    FormatterOptions? Options,
    IReadOnlyList<ResolvedValue> Values,
    IReadOnlyList<Diagnostic> Diagnostics);

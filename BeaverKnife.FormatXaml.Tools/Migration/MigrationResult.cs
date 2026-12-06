namespace BeaverKnife.FormatXaml.Tools.Migration;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal sealed record MigrationResult(
    IReadOnlyList<MigrationItem> Items,
    IReadOnlyList<KeyValuePair<string, object?>>? Configuration,
    IReadOnlyList<Diagnostic> Diagnostics);

namespace BeaverKnife.FormatXaml.Core.Files;

public sealed record TargetSelection(IReadOnlyList<string> Files, IReadOnlyList<string> Outside);

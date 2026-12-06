namespace VSExtensions.FormatXaml.Core.Formatting;

public readonly record struct TextEdit(int Offset, int Length, string Replacement);

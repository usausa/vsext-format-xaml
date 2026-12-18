namespace BeaverKnife.FormatXaml.Core.Cli;

internal sealed record CliOutput(int ExitCode, string Output, string Error, ReadOnlyMemory<byte> Content);

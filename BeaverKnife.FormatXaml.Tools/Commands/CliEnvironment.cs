namespace BeaverKnife.FormatXaml.Tools.Commands;

internal sealed record CliEnvironment(
    TextWriter Output,
    TextWriter Error,
    string CurrentDirectory,
    Func<byte[]> ReadStandardInput,
    Action<ReadOnlyMemory<byte>> WriteStandardOutput);

namespace BeaverKnife.FormatXaml.Core.Cli;

using BeaverKnife.FormatXaml.Tools.Commands;

internal static class CliRunner
{
    public static async Task<CliOutput> RunAsync(string currentDirectory, Func<byte[]> readStandardInput, CancellationToken cancellationToken, params string[] args)
    {
        var output = new StringWriter();
        await using var outputScope = output.ConfigureAwait(true);
        var error = new StringWriter();
        await using var errorScope = error.ConfigureAwait(true);
        var content = new MemoryStream();
        await using var contentScope = content.ConfigureAwait(true);
        var environment = new CliEnvironment(output, error, currentDirectory, readStandardInput, x => content.Write(x.Span));
        var exitCode = await new CliApplication(environment).RunAsync(args, cancellationToken).ConfigureAwait(true);
        return new CliOutput(exitCode, output.ToString(), error.ToString(), content.ToArray());
    }

    public static Task<CliOutput> RunAsync(string currentDirectory, byte[] stdin, CancellationToken cancellationToken, params string[] args) =>
        RunAsync(currentDirectory, () => stdin, cancellationToken, args);

    public static Task<CliOutput> RunAsync(string currentDirectory, params string[] args) =>
        RunAsync(currentDirectory, [], TestContext.Current.CancellationToken, args);
}

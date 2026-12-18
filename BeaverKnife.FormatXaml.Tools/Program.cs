using System.Text;

using BeaverKnife.FormatXaml.Tools.Commands;

var encoding = new UTF8Encoding(false);
Console.OutputEncoding = encoding;

using var cancellation = new ConsoleCancellation();

var environment = new CliEnvironment(
    Console.Out,
    Console.Error,
    Directory.GetCurrentDirectory(),
    static () =>
    {
        using var input = Console.OpenStandardInput();
        using var buffer = new MemoryStream();
        input.CopyTo(buffer);
        return buffer.ToArray();
    },
    static content =>
    {
        using var output = Console.OpenStandardOutput();
        output.Write(content.Span);
    });

return await new CliApplication(environment).RunAsync(args, cancellation.Token).ConfigureAwait(false);

namespace BeaverKnife.FormatXaml.Tools.Commands;

internal sealed class ConsoleCancellation : IDisposable
{
    private readonly CancellationTokenSource source = new();

    public ConsoleCancellation()
    {
        Console.CancelKeyPress += OnCancelKeyPress;
    }

    public CancellationToken Token => source.Token;

    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;
        source.Dispose();
    }

    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        source.Cancel();
    }
}

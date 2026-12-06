namespace VSExtensions.FormatXaml.VisualStudio.Documents;

using System.Diagnostics;
using System.Globalization;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Documents;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Documents;

using VSExtensions.FormatXaml.VisualStudio.Resources;

public sealed class SaveFormattingListener : IDocumentEventsListener
{
    private static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(3);

    private static readonly string LogPath = Path.Combine(Path.GetTempPath(), "VSExtensions.FormatXaml", "poc.log");

    private readonly VisualStudioExtensibility extensibility;

    private readonly Lock sync = new();

    private readonly StreamWriter fileWriter;

    private readonly TextWriter fileLog;

    private Task? initializeTask;

    private IDisposable? subscription;

    private OutputChannel? output;

    public SaveFormattingListener(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
        Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
        fileWriter = new StreamWriter(new FileStream(LogPath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite));
        fileLog = TextWriter.Synchronized(fileWriter);
    }

    public void Dispose()
    {
        subscription?.Dispose();
        output?.Dispose();
        fileLog.Dispose();
        fileWriter.Dispose();
    }

    public Task EnsureSubscribedAsync()
    {
        lock (sync)
        {
            return initializeTask ??= SubscribeAsync();
        }
    }

    public async Task LogAsync(string message)
    {
        await EnsureSubscribedAsync().ConfigureAwait(false);
        await WriteLogAsync(message).ConfigureAwait(false);
    }

    private async Task SubscribeAsync()
    {
        output = await extensibility.Views().Output.CreateOutputChannelAsync(Strings.OutputChannelName, CancellationToken.None).ConfigureAwait(false);
        subscription = await extensibility.Documents().SubscribeAsync(this, @"\.a?xaml(\?|$)", CancellationToken.None).ConfigureAwait(false);
        await WriteLogAsync("Subscribed").ConfigureAwait(false);
    }

    public Task SavingAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Saving", e, SavingCoreAsync, token);

    public Task SavedAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Saved", e, SavedCoreAsync, token);

    public Task OpenedAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Opened", e, null, token);

    public Task ClosedAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Closed", e, null, token);

    public Task RenamedAsync(RenamedDocumentEventArgs e, CancellationToken token) => HandleAsync("Renamed", e, null, token);

    public Task ShownAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Shown", e, null, token);

    public Task HiddenAsync(DocumentEventArgs e, CancellationToken token) => HandleAsync("Hidden", e, null, token);

    private async Task HandleAsync(string name, DocumentEventArgs e, Func<DocumentEventArgs, CancellationToken, Task>? handler, CancellationToken token)
    {
        if (!IsTarget(e.Moniker))
        {
            return;
        }

        await WriteLogAsync($"Event {name} {e.Moniker}").ConfigureAwait(false);
        if (handler is null)
        {
            return;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(HandlerTimeout);
        try
        {
            await handler(e, timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            await WriteLogAsync($"{name} timed out {e.Moniker}").ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            await WriteLogAsync($"{name} failed {ex}").ConfigureAwait(false);
            throw;
        }
    }

    private static bool IsTarget(Uri moniker)
    {
        var path = moniker.IsAbsoluteUri ? moniker.AbsolutePath : moniker.OriginalString;
        return path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase);
    }

    private async Task SavingCoreAsync(DocumentEventArgs e, CancellationToken token)
    {
        var stopwatch = Stopwatch.StartNew();
        var text = await GetTextDocumentAsync(e.Moniker, token).ConfigureAwait(false);
        if (text is null)
        {
            await WriteLogAsync($"Saving {e.Moniker}: document not found").ConfigureAwait(false);
            return;
        }

        var source = text.Text.CopyToString();
        if (!PocTransform.TryGetDelay(source, out var delay))
        {
            await WriteLogAsync($"Saving {e.Moniker}: marker not found").ConfigureAwait(false);
            return;
        }

        var edits = PocTransform.CreateEdits(source);
        await WriteLogAsync($"Saving {e.Moniker}: version={text.RpcContract.Version} dirty={text.IsDirty} edits={edits.Count} delay={delay}").ConfigureAwait(false);

        if (delay > 0)
        {
            await Task.Delay(delay, token).ConfigureAwait(false);
        }

        if (edits.Count == 0)
        {
            return;
        }

        var response = await extensibility.Editor().EditAsync(
            batch =>
            {
                var editor = text.AsEditable(batch);
                for (var i = edits.Count - 1; i >= 0; i--)
                {
                    var edit = edits[i];
                    editor.Replace(new TextRange(text, edit.Offset, edit.Length), edit.Replacement);
                }
            },
            token).ConfigureAwait(false);

        await WriteLogAsync($"Edited {e.Moniker}: succeeded={response.Succeeded} message={response.Message} elapsed={stopwatch.ElapsedMilliseconds}ms").ConfigureAwait(false);
    }

    private async Task SavedCoreAsync(DocumentEventArgs e, CancellationToken token)
    {
        var text = await GetTextDocumentAsync(e.Moniker, token).ConfigureAwait(false);
        if (text is null)
        {
            return;
        }

        var source = text.Text.CopyToString();
        if (!PocTransform.TryGetDelay(source, out _))
        {
            return;
        }

        var disk = e.Moniker.IsFile ? await File.ReadAllTextAsync(e.Moniker.LocalPath, token).ConfigureAwait(false) : null;
        await WriteLogAsync($"Saved {e.Moniker}: version={text.RpcContract.Version} dirty={text.IsDirty} diskMatchesBuffer={String.Equals(disk, source, StringComparison.Ordinal)}").ConfigureAwait(false);
    }

    private Task<ITextDocumentSnapshot?> GetTextDocumentAsync(Uri moniker, CancellationToken token) =>
        extensibility.Documents().GetTextDocumentSnapshotAsync(new DocumentSnapshot(moniker, true, false, true), token);

    private async Task WriteLogAsync(string message)
    {
        var line = $"[{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)}] {message}";
        await fileLog.WriteLineAsync(line).ConfigureAwait(false);
        await fileLog.FlushAsync().ConfigureAwait(false);

        if (output is not null)
        {
            await output.Writer.WriteLineAsync(line).ConfigureAwait(false);
        }
    }
}

namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;
using BeaverKnife.FormatXaml.VisualStudio.Settings;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.RpcContracts.Documents;

public sealed class SaveFormattingListener : IDocumentEventsListener
{
    private const string Trigger = "Save";

    private readonly VisualStudioExtensibility extensibility;

    private readonly DocumentFormatter formatter;

    private readonly OutputLog log;

    private readonly ConcurrentDictionary<string, bool> running = new(StringComparer.OrdinalIgnoreCase);

    private readonly Lock sync = new();

    private readonly List<IDisposable> subscriptions = [];

    private Task? initializeTask;

    private bool enabled = true;

    private int saveTimeout = FormatXamlSettings.DefaultSaveTimeout;

    public SaveFormattingListener(VisualStudioExtensibility extensibility, DocumentFormatter formatter, OutputLog log)
    {
        this.extensibility = extensibility;
        this.formatter = formatter;
        this.log = log;
    }

    public void Dispose()
    {
        lock (sync)
        {
            foreach (var subscription in subscriptions)
            {
                subscription.Dispose();
            }

            subscriptions.Clear();
        }
    }

    public Task EnsureSubscribedAsync()
    {
        lock (sync)
        {
            return initializeTask ??= SubscribeAsync();
        }
    }

    public async Task SavingAsync(DocumentEventArgs e, CancellationToken token)
    {
        if (!Volatile.Read(ref enabled) || !DocumentFormatter.IsTarget(e.Moniker))
        {
            return;
        }

        var path = DocumentFormatter.GetDisplayPath(e.Moniker);
        if (!running.TryAdd(path, true))
        {
            await log.WriteAsync($"{Trigger} {path}: skipped (already running)").ConfigureAwait(false);
            return;
        }

        var stopwatch = Stopwatch.StartNew();
        var timeout = Volatile.Read(ref saveTimeout);
        var work = new SaveWork(path);
        var task = Task.Run(() => RunAsync(e.Moniker, work, timeout, token), CancellationToken.None);
        try
        {
            var outcome = await task.WaitAsync(TimeSpan.FromMilliseconds(timeout), token).ConfigureAwait(false);
            await log.WriteOutcomeAsync(Trigger, path, outcome, stopwatch.Elapsed, work.Trace).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is TimeoutException || (ex is OperationCanceledException && !token.IsCancellationRequested))
        {
            work.Abandon();
            var message = String.Format(CultureInfo.InvariantCulture, "Formatting on save exceeded {0} ms.", timeout);
            await log.WriteOutcomeAsync(Trigger, path, FormatOutcome.Failed(DiagnosticCodes.Timeout, message), stopwatch.Elapsed, work.Trace).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await log.WriteOutcomeAsync(Trigger, path, FormatOutcome.Failed(DiagnosticCodes.InternalError, ex.ToString()), stopwatch.Elapsed, work.Trace).ConfigureAwait(false);
            throw;
        }
    }

    public Task SavedAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task OpenedAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task ClosedAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task RenamedAsync(RenamedDocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task ShownAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    public Task HiddenAsync(DocumentEventArgs e, CancellationToken token) => Task.CompletedTask;

    private async Task<FormatOutcome> RunAsync(Uri moniker, SaveWork work, int timeout, CancellationToken token)
    {
        try
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            cancellation.CancelAfter(timeout);
            return await formatter.FormatAsync(moniker, null, work.Trace, cancellation.Token).ConfigureAwait(false);
        }
        finally
        {
            running.TryRemove(work.Path, out _);
            if (work.Complete())
            {
                await log.WriteAsync(String.Format(CultureInfo.InvariantCulture, "{0} {1}: abandoned work ended {2} ms [{3}]", Trigger, work.Path, (long)work.Trace.Elapsed.TotalMilliseconds, work.Trace)).ConfigureAwait(false);
            }
        }
    }

    private async Task SubscribeAsync()
    {
        var settings = extensibility.Settings();
        var enabledSubscription = await settings.SubscribeAsync(
            FormatXamlSettings.FormatOnSave,
            CancellationToken.None,
            value => Volatile.Write(ref enabled, value.ValueOrDefault(true))).ConfigureAwait(false);
        var timeoutSubscription = await settings.SubscribeAsync(
            FormatXamlSettings.SaveTimeout,
            CancellationToken.None,
            value => Volatile.Write(ref saveTimeout, value.ValueOrDefault(FormatXamlSettings.DefaultSaveTimeout))).ConfigureAwait(false);
        var documentSubscription = await extensibility.Documents().SubscribeAsync(this, @"\.a?xaml(\?|$)", CancellationToken.None).ConfigureAwait(false);
        lock (sync)
        {
            subscriptions.Add(enabledSubscription);
            subscriptions.Add(timeoutSubscription);
            subscriptions.Add(documentSubscription);
        }
    }
}

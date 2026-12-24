namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using System.Diagnostics;
using System.Globalization;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.RpcContracts.ProgressReporting;

public sealed class BulkFormatter
{
    private static readonly TimeSpan FileTimeout = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan ReportInterval = TimeSpan.FromMilliseconds(100);

    private readonly VisualStudioExtensibility extensibility;

    private readonly OpenDocuments documents;

    private readonly DocumentFormatter formatter;

    private readonly OutputLog log;

    private readonly ErrorListReporter reporter;

    private int running;

    public BulkFormatter(VisualStudioExtensibility extensibility, OpenDocuments documents, DocumentFormatter formatter, OutputLog log, ErrorListReporter reporter)
    {
        this.extensibility = extensibility;
        this.documents = documents;
        this.formatter = formatter;
        this.log = log;
        this.reporter = reporter;
    }

    public async Task RunAsync(BulkScope scope, IClientContext context, CancellationToken cancellationToken)
    {
        var title = $"Format XAML in {scope}";
        string message;
        if (Interlocked.Exchange(ref running, 1) != 0)
        {
            message = "Formatting is already running.";
        }
        else
        {
            try
            {
                message = await FormatAsync(scope, title, context, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                Volatile.Write(ref running, 0);
            }
        }

        await extensibility.Shell().ShowPromptAsync(message, PromptOptions.OK with { Title = title }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<string> FormatAsync(BulkScope scope, string title, IClientContext context, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        using var progress = await extensibility.Shell().StartProgressReportingAsync(title, new ProgressReporterOptions(true), cancellationToken).ConfigureAwait(false);
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, progress.CancellationToken);
        var result = new BulkResult();
        try
        {
            var targets = await BulkTargets.SelectAsync(extensibility, scope, context, cancellation.Token).ConfigureAwait(false);
            if (targets is null)
            {
                return "Select one project or folder in Solution Explorer.";
            }

            if (targets.Files.Count + targets.Outside.Count == 0)
            {
                return "No XAML files were found.";
            }

            foreach (var path in targets.Outside)
            {
                var outcome = FormatOutcome.Skipped("outside the solution and project folders");
                result.Add(outcome);
                await log.WriteAsync($"{scope} {path}: skipped ({outcome.Message})").ConfigureAwait(false);
            }

            var nextReport = TimeSpan.Zero;
            for (var i = 0; i < targets.Files.Count; i++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var path = targets.Files[i];
                if (stopwatch.Elapsed >= nextReport)
                {
                    progress.Report(new ProgressStatus(i * 100 / targets.Files.Count, $"{i + 1}/{targets.Files.Count} {Path.GetFileName(path)}"));
                    nextReport = stopwatch.Elapsed + ReportInterval;
                }

                await FormatFileAsync(scope, path, result, cancellation.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            result.StopReason = "Canceled.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result.StopReason = $"Stopped by an error: {ex.Message}";
        }

        await log.WriteAsync(String.Format(CultureInfo.InvariantCulture, "{0}: {1} {2} ms", scope, result, (long)stopwatch.Elapsed.TotalMilliseconds)).ConfigureAwait(false);
        return result.CreateMessage();
    }

    private async Task FormatFileAsync(BulkScope scope, string path, BulkResult result, CancellationToken cancellationToken)
    {
        var trace = new FormatTrace();
        FormatOutcome outcome;
        using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            try
            {
                trace.Begin("lookup");
                var document = await documents.FindAsync(path, cancellationToken).ConfigureAwait(false);
                timeout.CancelAfter(FileTimeout);
                outcome = document is null
                    ? FormatFile(path, trace, timeout.Token)
                    : await formatter.FormatAsync(document.Moniker, false, document.IsReadOnly, trace, timeout.Token).ConfigureAwait(false);
                if (document is not null && outcome.Kind == FormatOutcomeKind.Formatted)
                {
                    var saved = !document.IsDirty && !outcome.HasOtherChanges && await formatter.SaveAsync(path, trace, CancellationToken.None).ConfigureAwait(false);
                    outcome = outcome with { LeftUnsaved = !saved };
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                outcome = FormatOutcome.Failed(DiagnosticCodes.Timeout, String.Format(CultureInfo.InvariantCulture, "Formatting exceeded {0} seconds.", FileTimeout.TotalSeconds));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                outcome = FormatOutcome.Failed(DiagnosticCodes.InternalError, ex.Message);
            }
        }

        result.Add(outcome);
        if (outcome.Kind != FormatOutcomeKind.Unchanged)
        {
            await log.WriteOutcomeAsync(scope.ToString(), path, outcome, trace.Elapsed, trace).ConfigureAwait(false);
        }

        await reporter.UpdateAsync(path, outcome, cancellationToken).ConfigureAwait(false);
    }

    private static FormatOutcome FormatFile(string path, FormatTrace trace, CancellationToken cancellationToken)
    {
        try
        {
            trace.Begin("options");
            var configuration = OptionsResolver.Resolve(path);
            if (configuration.IsExcluded)
            {
                return FormatOutcome.Skipped($"excluded by {configuration.ConfigurationPath}");
            }

            trace.Begin("file");
            var result = FileFormatter.FormatAndWrite(path, configuration, cancellationToken);
            return result.Status switch
            {
                FileFormatStatus.Unchanged => FormatOutcome.Unchanged,
                FileFormatStatus.Formatted => FormatOutcome.Formatted(result.Edits.Count) with { Diagnostics = result.Diagnostics },
                _ => FormatOutcome.Failed(result.Diagnostics)
            };
        }
        finally
        {
            trace.End();
        }
    }
}

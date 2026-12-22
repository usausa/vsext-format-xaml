namespace BeaverKnife.FormatXaml.VisualStudio.Diagnostics;

using System.Collections.Concurrent;
using System.Globalization;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.ServiceHub.Framework;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.ProjectSystem.Query;
using Microsoft.VisualStudio.RpcContracts.DiagnosticManagement;
using Microsoft.VisualStudio.RpcContracts.Utilities;
using Microsoft.VisualStudio.Threading;

using CoreDiagnostic = BeaverKnife.FormatXaml.Core.Diagnostics.Diagnostic;
using CoreSeverity = BeaverKnife.FormatXaml.Core.Diagnostics.DiagnosticSeverity;
using RpcDiagnostic = Microsoft.VisualStudio.RpcContracts.DiagnosticManagement.Diagnostic;
using RpcSeverity = Microsoft.VisualStudio.RpcContracts.DiagnosticManagement.DiagnosticSeverity;

public sealed class ErrorListReporter : IDisposable
{
    private const string ProviderName = "Format XAML";

    private readonly OutputLog log;

    private readonly ConcurrentDictionary<string, Uri> reported = new(StringComparer.OrdinalIgnoreCase);

    private readonly WorkspacesExtensibility workspaces;

    private readonly ServiceBrokerClient client;

    public ErrorListReporter(VisualStudioExtensibility extensibility, JoinableTaskFactory joinableTaskFactory, OutputLog log)
    {
        this.log = log;
        client = new ServiceBrokerClient(extensibility.ServiceBroker, joinableTaskFactory);
        workspaces = extensibility.Workspaces();
        workspaces.QueryableSpaceChanged += OnSolutionChangedAsync;
    }

    public void Dispose()
    {
        workspaces.QueryableSpaceChanged -= OnSolutionChangedAsync;
        workspaces.Dispose();
        client.Dispose();
    }

    public Task UpdateAsync(string path, FormatOutcome outcome, CancellationToken cancellationToken)
    {
        if (outcome.Kind != FormatOutcomeKind.Failed || outcome.Diagnostics.Count == 0)
        {
            return ClearAsync(path, cancellationToken);
        }

        return outcome.Document is { } document
            ? ReportAsync(path, document.Uri, document.RpcContract.Version, outcome.Diagnostics.Select(x => Create(x, GetRange(document, x))).ToList(), cancellationToken)
            : ReportAsync(path, new Uri(path), 0, outcome.Diagnostics.Select(static x => Create(x, GetRange(x))).ToList(), cancellationToken);
    }

    public Task ClearAsync(string path, CancellationToken cancellationToken) =>
        reported.TryGetValue(path, out var uri) ? ReportAsync(path, uri, 0, [], cancellationToken) : Task.CompletedTask;

    private async Task OnSolutionChangedAsync(ProjectQueryableSpaceChangedEventArgs e)
    {
        try
        {
            foreach (var (path, uri) in reported)
            {
                await ReportAsync(path, uri, 0, [], CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await log.WriteAsync($"Error list: update failed: {ex.Message}").ConfigureAwait(false);
        }
    }

    private async Task ReportAsync(string path, Uri uri, int version, List<RpcDiagnostic> diagnostics, CancellationToken cancellationToken)
    {
        if (reported.TryGetValue(path, out var previous) && (previous != uri))
        {
            await SetAsync(previous, 0, [], cancellationToken).ConfigureAwait(false);
        }

        await SetAsync(uri, version, diagnostics, cancellationToken).ConfigureAwait(false);
        if (diagnostics.Count > 0)
        {
            reported[path] = uri;
            await log.WriteAsync(String.Format(CultureInfo.InvariantCulture, "Error list {0}: {1} diagnostics", path, diagnostics.Count)).ConfigureAwait(false);
        }
        else
        {
            reported.TryRemove(path, out _);
            await log.WriteAsync($"Error list {path}: cleared").ConfigureAwait(false);
        }
    }

    private async Task SetAsync(Uri uri, int version, List<RpcDiagnostic> diagnostics, CancellationToken cancellationToken)
    {
        using var rental = await client.GetProxyAsync<IDiagnosticManagerService>(VisualStudioServices.VS2019_7.DiagnosticManagerService, cancellationToken).ConfigureAwait(false);
        var service = rental.Proxy ?? throw new InvalidOperationException("The diagnostic manager service is not available.");
        await service.SetDiagnosticsAsync(uri.ToString(), [new DiagnosticCollection(uri, version, diagnostics)], cancellationToken).ConfigureAwait(false);
    }

    private static Range GetRange(ITextDocumentSnapshot snapshot, CoreDiagnostic diagnostic)
    {
        var start = diagnostic.Location is null ? Math.Clamp(diagnostic.Offset ?? 0, 0, snapshot.Length) : 0;
        var length = diagnostic.Location is null && diagnostic.Offset is not null ? Math.Min(Math.Max(diagnostic.Length ?? 1, 1), snapshot.Length - start) : 0;
        return new TextRange(snapshot, start, length).RpcContract;
    }

    private static Range GetRange(CoreDiagnostic diagnostic)
    {
        var line = diagnostic.Location is null && diagnostic.Line is { } lineNumber ? lineNumber - 1 : 0;
        var column = diagnostic.Location is null && diagnostic.Column is { } columnNumber ? columnNumber - 1 : 0;
        return new Range(line, column, line, column);
    }

    private static RpcDiagnostic Create(CoreDiagnostic diagnostic, Range range)
    {
        var message = diagnostic.Location is { } location
            ? String.Format(CultureInfo.InvariantCulture, "{0}{1}: {2}", location.Path, location.Line is { } line ? $"({line})" : string.Empty, diagnostic.Message)
            : diagnostic.Message;
        var severity = diagnostic.Severity switch
        {
            CoreSeverity.Info => RpcSeverity.Information,
            CoreSeverity.Warning => RpcSeverity.Warning,
            _ => RpcSeverity.Error
        };
        return new RpcDiagnostic(message, diagnostic.Code, severity, range, default, null, null, ProviderName);
    }
}

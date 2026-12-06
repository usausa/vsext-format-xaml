namespace BeaverKnife.FormatXaml.VisualStudio.Diagnostics;

using System.Collections.Concurrent;
using System.Globalization;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.ServiceHub.Framework;
using Microsoft.VisualStudio;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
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

    private readonly DocumentFormatter formatter;

    private readonly OutputLog log;

    private readonly ConcurrentDictionary<string, Uri> reported = new(StringComparer.OrdinalIgnoreCase);

    private readonly ServiceBrokerClient client;

    public ErrorListReporter(VisualStudioExtensibility extensibility, JoinableTaskFactory joinableTaskFactory, DocumentFormatter formatter, OutputLog log)
    {
        this.formatter = formatter;
        this.log = log;
        client = new ServiceBrokerClient(extensibility.ServiceBroker, joinableTaskFactory);
    }

    public void Dispose()
    {
        client.Dispose();
    }

    public async Task UpdateAsync(Uri moniker, ITextDocumentSnapshot? document, FormatOutcome outcome, CancellationToken cancellationToken)
    {
        var path = DocumentFormatter.GetDisplayPath(moniker);
        var failed = outcome.Kind == FormatOutcomeKind.Failed && outcome.Diagnostics.Count > 0;
        if (!failed && !reported.ContainsKey(path))
        {
            return;
        }

        var snapshot = failed && document is not null ? document : await formatter.GetSnapshotAsync(moniker, cancellationToken).ConfigureAwait(false);
        if (snapshot is null)
        {
            await ClearAsync(moniker, cancellationToken).ConfigureAwait(false);
            return;
        }

        var diagnostics = failed ? outcome.Diagnostics.Select(x => Create(snapshot, x)).ToList() : [];
        await SetAsync(snapshot.Uri, snapshot.RpcContract.Version, diagnostics, cancellationToken).ConfigureAwait(false);
        if (failed)
        {
            reported[path] = snapshot.Uri;
            await log.WriteAsync(String.Format(CultureInfo.InvariantCulture, "Error list {0}: {1} diagnostics", path, diagnostics.Count)).ConfigureAwait(false);
        }
        else
        {
            reported.TryRemove(path, out _);
            await log.WriteAsync($"Error list {path}: cleared").ConfigureAwait(false);
        }
    }

    public async Task ClearAsync(Uri moniker, CancellationToken cancellationToken)
    {
        var path = DocumentFormatter.GetDisplayPath(moniker);
        if (!reported.TryRemove(path, out var uri))
        {
            return;
        }

        await SetAsync(uri, 0, [], cancellationToken).ConfigureAwait(false);
        await log.WriteAsync($"Error list {path}: cleared").ConfigureAwait(false);
    }

    private async Task SetAsync(Uri uri, int version, IReadOnlyList<RpcDiagnostic> diagnostics, CancellationToken cancellationToken)
    {
        using var rental = await client.GetProxyAsync<IDiagnosticManagerService>(VisualStudioServices.VS2019_7.DiagnosticManagerService, cancellationToken).ConfigureAwait(false);
        var service = rental.Proxy ?? throw new InvalidOperationException("The diagnostic manager service is not available.");
        await service.SetDiagnosticsAsync(uri.ToString(), [new DiagnosticCollection(uri, version, diagnostics)], cancellationToken).ConfigureAwait(false);
    }

    private static RpcDiagnostic Create(ITextDocumentSnapshot snapshot, CoreDiagnostic diagnostic)
    {
        var start = diagnostic.Location is null ? Math.Clamp(diagnostic.Offset ?? 0, 0, snapshot.Length) : 0;
        var length = diagnostic.Location is null && diagnostic.Offset is not null ? Math.Min(Math.Max(diagnostic.Length ?? 1, 1), snapshot.Length - start) : 0;
        var message = diagnostic.Location is { } location
            ? String.Format(CultureInfo.InvariantCulture, "{0}{1}: {2}", location.Path, location.Line is { } line ? $"({line})" : string.Empty, diagnostic.Message)
            : diagnostic.Message;
        Range range = new TextRange(snapshot, start, length).RpcContract;
        var severity = diagnostic.Severity switch
        {
            CoreSeverity.Info => RpcSeverity.Information,
            CoreSeverity.Warning => RpcSeverity.Warning,
            _ => RpcSeverity.Error
        };
        return new RpcDiagnostic(message, diagnostic.Code, severity, range, default, null, null, ProviderName);
    }
}

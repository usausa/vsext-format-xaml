namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Documents;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Shell;
using Microsoft.VisualStudio.RpcContracts.Documents;

[VisualStudioContribution]
public sealed class FormatDocumentCommand : Command
{
    private const string Trigger = "Command";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly OpenDocuments documents;

    private readonly DocumentFormatter formatter;

    private readonly OutputLog log;

    private readonly ErrorListReporter reporter;

    public FormatDocumentCommand(VisualStudioExtensibility extensibility, OpenDocuments documents, DocumentFormatter formatter, OutputLog log, ErrorListReporter reporter)
        : base(extensibility)
    {
        this.documents = documents;
        this.formatter = formatter;
        this.log = log;
        this.reporter = reporter;
    }

    [SuppressMessage("Globalization", "CA1303:Do not pass literals as localized parameters", Justification = "Resolved from string-resources.json.")]
    [SuppressMessage("ReSharper", "LocalizableElement", Justification = "Resolved from string-resources.json.")]
    public override CommandConfiguration CommandConfiguration => new("%BeaverKnife.FormatXaml.VisualStudio.Commands.FormatDocumentCommand.DisplayName%")
    {
        Placements = [CommandPlacement.KnownPlacements.ToolsMenu],
        Shortcuts = [new CommandShortcutConfiguration(ModifierKey.Control, Key.K, ModifierKey.Control, Key.D2)],
        EnabledWhen = DocumentConstraints.ActiveXaml
    };

    public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var trace = new FormatTrace();
        string? path = null;
        FormatOutcome outcome;
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            cancellation.CancelAfter(Timeout);
            try
            {
                trace.Begin("lookup");
                if (await FindDocumentAsync(context, cancellation.Token).ConfigureAwait(false) is { } document)
                {
                    path = DocumentFormatter.GetDisplayPath(document.Moniker);
                    outcome = await formatter.FormatAsync(document.Moniker, false, false, trace, cancellation.Token).ConfigureAwait(false);
                }
                else
                {
                    outcome = FormatOutcome.Skipped("not an open XAML document");
                }
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var message = String.Format(CultureInfo.InvariantCulture, "Formatting exceeded {0} seconds.", Timeout.TotalSeconds);
                outcome = FormatOutcome.Failed(DiagnosticCodes.Timeout, message);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                outcome = FormatOutcome.Failed(DiagnosticCodes.InternalError, ex.Message);
            }
        }

        var name = path ?? "Active document";
        await log.WriteOutcomeAsync(Trigger, name, outcome, stopwatch.Elapsed, trace).ConfigureAwait(false);
        if (path is not null)
        {
            await reporter.UpdateAsync(path, outcome, cancellationToken).ConfigureAwait(false);
        }

        if (outcome.Kind == FormatOutcomeKind.Failed)
        {
            var message = String.Join(Environment.NewLine, outcome.Diagnostics.Select(x => OutputLog.FormatDiagnostic(name, x)));
            await Extensibility.Shell().ShowPromptAsync(message, PromptOptions.OK, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<DocumentSnapshot?> FindDocumentAsync(IClientContext context, CancellationToken cancellationToken)
    {
        var name = context.GetText(ClientContextKey.Shell.ActiveEditorFileName);
        var selection = context.GetText(ClientContextKey.Shell.ActiveSelectionPath);
        return await FindAsync(documents.FindPath(name, selection), cancellationToken).ConfigureAwait(false) ??
               await FindAsync(await GetActivePathAsync(context, name, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false) ??
               await FindAsync(IsTarget(selection, name) ? selection : null, cancellationToken).ConfigureAwait(false);
    }

    private static bool IsTarget(string? path, string? name) =>
        (path is not null) &&
        TargetFiles.IsTarget(path) &&
        Path.IsPathFullyQualified(path) &&
        (String.IsNullOrEmpty(name) || String.Equals(name, Path.GetFileName(path), StringComparison.OrdinalIgnoreCase));

    private static async Task<string?> GetActivePathAsync(IClientContext context, string? name, CancellationToken cancellationToken)
    {
        if (String.IsNullOrEmpty(name))
        {
            return null;
        }

        try
        {
            using var view = await context.GetActiveTextViewAsync(cancellationToken).ConfigureAwait(false);
            var path = view is null ? null : DocumentFormatter.GetDisplayPath(view.Document.Uri);
            return IsTarget(path, name) ? path : null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    private async Task<DocumentSnapshot?> FindAsync(string? path, CancellationToken cancellationToken) =>
        path is null ? null : await documents.FindAsync(path, cancellationToken).ConfigureAwait(false);
}

namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;
using Microsoft.VisualStudio.Extensibility.Shell;

[VisualStudioContribution]
public sealed class FormatDocumentCommand : Command
{
    private const string Trigger = "Command";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly DocumentFormatter formatter;

    private readonly OutputLog log;

    private readonly ErrorListReporter reporter;

    public FormatDocumentCommand(VisualStudioExtensibility extensibility, DocumentFormatter formatter, OutputLog log, ErrorListReporter reporter)
        : base(extensibility)
    {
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
        EnabledWhen = ActivationConstraint.Or(
            ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, DocumentFormatter.FileNamePattern),
            ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveSelectionFileName, DocumentFormatter.FileNamePattern))
    };

    public override async Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken)
    {
        using var view = await context.GetActiveTextViewAsync(cancellationToken).ConfigureAwait(false);
        if (view is null || !DocumentFormatter.IsTarget(view.Document.Uri))
        {
            return;
        }

        var document = view.Document;
        var path = DocumentFormatter.GetDisplayPath(document.Uri);
        var stopwatch = Stopwatch.StartNew();
        var trace = new FormatTrace();
        FormatOutcome outcome;
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            cancellation.CancelAfter(Timeout);
            try
            {
                outcome = await formatter.FormatAsync(document.Uri, document, false, trace, cancellation.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                var message = String.Format(CultureInfo.InvariantCulture, "Formatting exceeded {0} seconds.", Timeout.TotalSeconds);
                outcome = FormatOutcome.Failed(DiagnosticCodes.Timeout, message);
            }
        }

        await log.WriteOutcomeAsync(Trigger, path, outcome, stopwatch.Elapsed, trace).ConfigureAwait(false);
        await reporter.UpdateAsync(document.Uri, document, outcome, cancellationToken).ConfigureAwait(false);
        if (outcome.Kind == FormatOutcomeKind.Failed)
        {
            var message = String.Join(Environment.NewLine, outcome.Diagnostics.Select(x => OutputLog.FormatDiagnostic(path, x)));
            await Extensibility.Shell().ShowPromptAsync(message, PromptOptions.OK, cancellationToken).ConfigureAwait(false);
        }
    }
}

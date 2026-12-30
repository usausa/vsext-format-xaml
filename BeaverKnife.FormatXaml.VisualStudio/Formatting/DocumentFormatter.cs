namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;

public sealed class DocumentFormatter
{
    public const string FileNamePattern = @"(?i)\.a?xaml$";

    private const string CanceledMessage = "The edit was canceled.";

    private const int MaxAttempts = 3;

    private const int MaxEditOperations = 256;

    private readonly VisualStudioExtensibility extensibility;

    private readonly OpenDocuments documents;

    public DocumentFormatter(VisualStudioExtensibility extensibility, OpenDocuments documents)
    {
        this.extensibility = extensibility;
        this.documents = documents;
    }

    public static bool IsTarget(Uri moniker) => TargetFiles.IsTarget(moniker.IsAbsoluteUri ? moniker.AbsolutePath : moniker.OriginalString);

    public static string GetDisplayPath(Uri moniker) => moniker.IsAbsoluteUri && moniker.IsFile ? moniker.LocalPath : moniker.ToString();

    public async Task<FormatOutcome> FormatAsync(Uri moniker, SaveWork? saveWork, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
    {
        if (!moniker.IsAbsoluteUri || !moniker.IsFile)
        {
            return FormatOutcome.Skipped("The document is not a file.");
        }

        if (OpenDocuments.GetVersion(moniker) is not { } version)
        {
            return FormatOutcome.Skipped("The document is not a text document.");
        }

        try
        {
            return await FormatCoreAsync(moniker.LocalPath, version, saveWork, isReadOnly, trace, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            trace.End();
        }
    }

    private async Task<FormatOutcome> FormatCoreAsync(string path, int startVersion, SaveWork? saveWork, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
    {
        trace.Begin("options");
        var configuration = OptionsResolver.Resolve(path);
        if (configuration.IsExcluded)
        {
            return FormatOutcome.Skipped($"excluded by {configuration.ConfigurationPath}");
        }

        if (configuration.Options is not { } options)
        {
            return FormatOutcome.Failed(configuration.Diagnostics);
        }

        (int Version, int Count)? unknown = null;
        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            trace.Begin("snapshot");
            var document = await documents.ReadAsync(path, saveWork is null ? null : startVersion, cancellationToken).ConfigureAwait(false);
            if (document is null)
            {
                return FormatOutcome.TextMismatch;
            }

            var version = document.Snapshot.RpcContract.Version;
            if (version == unknown?.Version)
            {
                return FormatOutcome.Skipped(CanceledMessage);
            }

            trace.Begin("text");
            var source = document.Snapshot.Text.CopyToString();
            trace.Begin("format");
            var result = XamlFormatter.Format(source, options, cancellationToken);
            if (result.Status != FormatStatus.Success)
            {
                return FormatOutcome.Failed(result.Diagnostics) with { Document = document.Snapshot };
            }

            var count = result.Edits.Count;
            if (count == 0)
            {
                return unknown is { } applied ? FormatOutcome.Formatted(applied.Count) with { HasOtherChanges = true } : FormatOutcome.Unchanged;
            }

            if (isReadOnly)
            {
                return FormatOutcome.Failed(DiagnosticCodes.NotWritable, "The file is read-only.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            trace.Begin("edit");
            var edits = TextEdits.Merge(source, result.Edits, MaxEditOperations);
            var text = TextEdits.Apply(source, result.Edits);
            if (saveWork?.TryBeginEdit() == false)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            var state = await documents.EditAsync(document, edits, text, saveWork is null ? CancellationToken.None : cancellationToken).ConfigureAwait(false);
            if (state is DocumentEditState.Applied or DocumentEditState.Merged)
            {
                return FormatOutcome.Formatted(count) with { HasOtherChanges = (state == DocumentEditState.Merged) || (version != startVersion) };
            }

            if (state == DocumentEditState.Canceled)
            {
                return FormatOutcome.Skipped(CanceledMessage);
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (saveWork is not null)
            {
                break;
            }

            unknown = state == DocumentEditState.Unknown ? (version, count) : null;
        }

        return FormatOutcome.Failed(DiagnosticCodes.Conflict, "The document was changed while formatting.");
    }

    public async Task<bool> SaveAsync(string path, FormatTrace trace, CancellationToken cancellationToken)
    {
        trace.Begin("save");
        try
        {
            await extensibility.Documents().SaveDocumentAsync(OpenDocuments.CreateUri(path), cancellationToken).ConfigureAwait(false);
            return await documents.FindAsync(path, cancellationToken).ConfigureAwait(false) is not { IsDirty: true };
        }
        finally
        {
            trace.End();
        }
    }
}

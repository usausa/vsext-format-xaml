namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Editor;

public sealed class DocumentFormatter
{
    public const string FileNamePattern = @"\.a?xaml$";

    private const int MaxAttempts = 2;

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

    public async Task<FormatOutcome> FormatAsync(Uri moniker, ITextDocumentSnapshot? document, bool isSaving, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
    {
        if (!moniker.IsAbsoluteUri || !moniker.IsFile)
        {
            return FormatOutcome.Skipped("The document is not a file.");
        }

        try
        {
            return await FormatCoreAsync(moniker, document, isSaving, isReadOnly, trace, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            trace.End();
        }
    }

    private async Task<FormatOutcome> FormatCoreAsync(Uri moniker, ITextDocumentSnapshot? document, bool isSaving, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
    {
        trace.Begin("options");
        var configuration = OptionsResolver.Resolve(moniker.LocalPath);
        if (configuration.IsExcluded)
        {
            return FormatOutcome.Skipped($"excluded by {configuration.ConfigurationPath}");
        }

        if (configuration.Options is not { } options)
        {
            return FormatOutcome.Failed(configuration.Diagnostics);
        }

        for (var attempt = 0; attempt < MaxAttempts; attempt++)
        {
            trace.Begin("snapshot");
            var (snapshot, isReliable) = await documents.ReadAsync(moniker, document, isSaving, cancellationToken).ConfigureAwait(false);
            if (!isReliable)
            {
                return FormatOutcome.TextMismatch;
            }

            if (snapshot is null)
            {
                return FormatOutcome.Skipped("The document is not open.");
            }

            trace.Begin("text");
            var source = snapshot.Text.CopyToString();
            trace.Begin("format");
            var result = XamlFormatter.Format(source, options, cancellationToken);
            if (result.Status != FormatStatus.Success)
            {
                return FormatOutcome.Failed(result.Diagnostics) with { Document = snapshot };
            }

            if (result.Edits.Count == 0)
            {
                return FormatOutcome.Unchanged;
            }

            if (isReadOnly)
            {
                return FormatOutcome.Failed(DiagnosticCodes.NotWritable, "The file is read-only.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            trace.Begin("edit");
            var edits = TextEdits.Merge(source, result.Edits, MaxEditOperations);
            var response = await extensibility.Editor().EditAsync(
                batch =>
                {
                    var editor = snapshot.AsEditable(batch);
                    for (var i = edits.Count - 1; i >= 0; i--)
                    {
                        var edit = edits[i];
                        editor.Replace(new TextRange(snapshot, edit.Offset, edit.Length), edit.Replacement);
                    }
                },
                cancellationToken).ConfigureAwait(false);
            if (IsApplied(response))
            {
                return FormatOutcome.Formatted(result.Edits.Count);
            }

            if (isSaving || await documents.FindAsync(moniker.LocalPath, cancellationToken).ConfigureAwait(false) is not { } current)
            {
                break;
            }

            moniker = current.Moniker;
            document = null;
        }

        return FormatOutcome.Failed(DiagnosticCodes.Conflict, "The document was changed while formatting.");
    }

    public async Task<bool> SaveAsync(string path, FormatTrace trace, CancellationToken cancellationToken)
    {
        trace.Begin("save");
        try
        {
            await extensibility.Documents().SaveDocumentAsync(new Uri(path), cancellationToken).ConfigureAwait(false);
            return await documents.FindAsync(path, cancellationToken).ConfigureAwait(false) is not { IsDirty: true };
        }
        finally
        {
            trace.End();
        }
    }

    private static bool IsApplied(EditResponse response) =>
        response.Succeeded && (response.DocumentEditResults?.Values.All(static x => x.EditResult == EditResult.Success) ?? true);
}

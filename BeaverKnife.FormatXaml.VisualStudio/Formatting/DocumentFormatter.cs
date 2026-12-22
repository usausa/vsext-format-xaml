namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.Core.Formatting;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Documents;

public sealed class DocumentFormatter
{
    public const string FileNamePattern = @"\.a?xaml$";

    private const int MaxAttempts = 2;

    private const int MaxEditOperations = 256;

    private readonly VisualStudioExtensibility extensibility;

    public DocumentFormatter(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public static bool IsTarget(Uri moniker) => TargetFiles.IsTarget(moniker.IsAbsoluteUri ? moniker.AbsolutePath : moniker.OriginalString);

    public static string GetDisplayPath(Uri moniker) => moniker.IsAbsoluteUri && moniker.IsFile ? moniker.LocalPath : moniker.ToString();

    public async Task<FormatOutcome> FormatAsync(Uri moniker, ITextDocumentSnapshot? document, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
    {
        if (!moniker.IsAbsoluteUri || !moniker.IsFile)
        {
            return FormatOutcome.Skipped("The document is not a file.");
        }

        try
        {
            return await FormatCoreAsync(moniker, document, isReadOnly, trace, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            trace.End();
        }
    }

    private async Task<FormatOutcome> FormatCoreAsync(Uri moniker, ITextDocumentSnapshot? document, bool isReadOnly, FormatTrace trace, CancellationToken cancellationToken)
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
            var snapshot = document ?? await GetSnapshotAsync(moniker, cancellationToken).ConfigureAwait(false);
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
                return FormatOutcome.Failed(result.Diagnostics);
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
            if (response.Succeeded)
            {
                return FormatOutcome.Formatted(result.Edits.Count);
            }

            document = null;
        }

        return FormatOutcome.Failed(DiagnosticCodes.Conflict, "The document was changed while formatting.");
    }

    public async Task<DocumentSnapshot?> FindOpenDocumentAsync(string path, CancellationToken cancellationToken)
    {
        var document = await extensibility.Documents().GetOpenDocumentAsync(new Uri(path), cancellationToken).ConfigureAwait(false);
        return document is { IsInitialized: true } ? document : null;
    }

    public async Task<bool> SaveAsync(string path, FormatTrace trace, CancellationToken cancellationToken)
    {
        trace.Begin("save");
        try
        {
            await extensibility.Documents().SaveDocumentAsync(new Uri(path), cancellationToken).ConfigureAwait(false);
            return await FindOpenDocumentAsync(path, cancellationToken).ConfigureAwait(false) is not { IsDirty: true };
        }
        finally
        {
            trace.End();
        }
    }

    public Task<ITextDocumentSnapshot?> GetSnapshotAsync(Uri moniker, CancellationToken cancellationToken) =>
        extensibility.Documents().GetTextDocumentSnapshotAsync(new DocumentSnapshot(moniker, true, false, true), cancellationToken);
}

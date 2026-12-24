namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using System.Globalization;

using BeaverKnife.FormatXaml.Core.Files;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Documents;
using Microsoft.VisualStudio.RpcContracts.Editor;

using CoreTextEdit = BeaverKnife.FormatXaml.Core.Formatting.TextEdit;

public sealed class OpenDocuments
{
    private const string VersionQuery = "?" + DocumentSnapshot.DocumentVersionUriQueryPartName + "=";

    private const int MaxCopies = 3;

    private static readonly TimeSpan ArrivalLimit = TimeSpan.FromMilliseconds(500);

    private static readonly TimeSpan ResponseLimit = TimeSpan.FromMilliseconds(100);

    private readonly VisualStudioExtensibility extensibility;

    private readonly Lock sync = new();

    private readonly Dictionary<string, DocumentCopy> copies = new(StringComparer.OrdinalIgnoreCase);

    private readonly HashSet<string> reservedPaths = new(StringComparer.Ordinal);

    private readonly Dictionary<string, HashSet<string>> openPaths = new(StringComparer.OrdinalIgnoreCase);

    private Task? prepareTask;

    public OpenDocuments(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public static Uri CreateUri(string path, string query = "")
    {
        var text = path.Replace("%", "%25", StringComparison.Ordinal).Replace("#", "%23", StringComparison.Ordinal);
        return new UriBuilder(Uri.UriSchemeFile + ":" + text) { Query = query }.Uri;
    }

    public static int? GetVersion(Uri moniker)
    {
        var query = moniker.Query;
        return query.StartsWith(VersionQuery, StringComparison.Ordinal) && Int32.TryParse(query.AsSpan(VersionQuery.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var version)
            ? version
            : null;
    }

    public Task OpenedAsync(string path)
    {
        lock (sync)
        {
            Open(path);
            openPaths[path] = CreatePaths(path);
            if (prepareTask is null or { IsFaulted: true })
            {
                prepareTask = extensibility.Editor().EditAsync(static _ => { }, CancellationToken.None);
            }

            return prepareTask;
        }
    }

    public void Closed(string path)
    {
        lock (sync)
        {
            Close(path);
            openPaths.Remove(path);
        }
    }

    public void Renamed(string oldPath, string newPath)
    {
        lock (sync)
        {
            Close(oldPath);
            Open(newPath);
            var paths = openPaths.Remove(oldPath, out var value) ? value : CreatePaths(oldPath);
            paths.Add(newPath);
            openPaths[newPath] = paths;
        }
    }

    public string? FindPath(string? activeName, string? selectedPath)
    {
        lock (sync)
        {
            var candidates = openPaths.Where(x => String.IsNullOrEmpty(activeName) || HasName(x.Value, activeName)).ToList();
            var matches = candidates.FindAll(x => String.Equals(x.Key, selectedPath, StringComparison.OrdinalIgnoreCase));
            if ((matches.Count == 0) && (selectedPath is not null))
            {
                matches = candidates.FindAll(x => x.Value.Contains(selectedPath));
            }

            if ((matches.Count == 0) && (activeName is not null) && TargetFiles.IsTarget(activeName))
            {
                matches = candidates;
            }

            return matches.Count == 1 ? matches[0].Key : null;
        }
    }

    public async Task<DocumentSnapshot?> FindAsync(string path, CancellationToken cancellationToken)
    {
        Uri moniker;
        try
        {
            moniker = CreateUri(path);
        }
        catch (UriFormatException)
        {
            return null;
        }

        var document = await extensibility.Documents().GetOpenDocumentAsync(moniker, cancellationToken).ConfigureAwait(false);
        return document is { IsInitialized: true } ? document : null;
    }

    public async Task<DocumentText?> ReadAsync(string path, int? savingVersion, CancellationToken cancellationToken)
    {
        for (var i = 0; i < MaxCopies; i++)
        {
            DocumentCopy copy;
            lock (sync)
            {
                copy = GetCopy(path);
            }

            ITextDocumentSnapshot? snapshot = null;
            try
            {
                var isLast = i == MaxCopies - 1;
                snapshot = await ReadCopyAsync(path, copy, savingVersion, isLast).WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                if (snapshot is null)
                {
                    Discard(path, copy);
                }
            }

            if (snapshot is not null)
            {
                return new DocumentText(copy, snapshot);
            }
        }

        return null;
    }

    public async Task<DocumentEditState> EditAsync(DocumentText document, IReadOnlyList<CoreTextEdit> edits, string text, CancellationToken cancellationToken)
    {
        var response = ApplyAsync(document.Snapshot, edits, cancellationToken);
        var arrival = HasTextAsync(document.Copy, document.Snapshot.RpcContract.Version + 1, text);
        if (await Task.WhenAny(response, arrival).ConfigureAwait(false) == arrival)
        {
            if (await arrival.ConfigureAwait(false) is not { } hasText)
            {
                return await response.ConfigureAwait(false);
            }

            if (hasText)
            {
                return DocumentEditState.Applied;
            }
        }
        else if (response.IsCompletedSuccessfully && (await response.ConfigureAwait(false) is DocumentEditState.Rejected or DocumentEditState.Canceled))
        {
            return await response.ConfigureAwait(false);
        }

        var completion = Task.WhenAll(response, arrival).WaitAsync(ArrivalLimit, CancellationToken.None);
        await completion.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var isExpected = arrival.IsCompleted ? await arrival.ConfigureAwait(false) : null;
        if (isExpected == true)
        {
            return DocumentEditState.Applied;
        }

        var state = response.IsCompleted ? await response.ConfigureAwait(false) : DocumentEditState.Unknown;
        return (state == DocumentEditState.Applied) && (isExpected == false) ? DocumentEditState.Rejected : state;
    }

    private static HashSet<string> CreatePaths(string path) => new(StringComparer.OrdinalIgnoreCase) { path };

    private static bool HasName(IEnumerable<string> paths, string name) =>
        paths.Any(x => String.Equals(Path.GetFileName(x), name, StringComparison.OrdinalIgnoreCase));

    private async Task<DocumentEditState> ApplyAsync(ITextDocumentSnapshot snapshot, IReadOnlyList<CoreTextEdit> edits, CancellationToken cancellationToken)
    {
        try
        {
            var response = await extensibility.Editor().EditAsync(
                batch =>
                {
                    var editor = snapshot.AsEditable(batch);
                    for (var i = edits.Count - 1; i >= 0; i--)
                    {
                        editor.Replace(new TextRange(snapshot, edits[i].Offset, edits[i].Length), edits[i].Replacement);
                    }
                },
                cancellationToken).ConfigureAwait(false);
            var results = response.DocumentEditResults?.Values.ToList() ?? [];
            if (!response.Succeeded || results.Exists(static x => x.EditResult != EditResult.Success))
            {
                return DocumentEditState.Rejected;
            }

            var versionCount = results.Max(static x => (int?)x.After.RpcContract.Version) - snapshot.RpcContract.Version;
            return versionCount switch
            {
                1 => DocumentEditState.Applied,
                > 1 => DocumentEditState.Merged,
                _ => DocumentEditState.Canceled
            };
        }
        catch (Exception ex) when (ex is ArgumentException or OperationCanceledException)
        {
            return DocumentEditState.Unknown;
        }
    }

    private async Task<bool?> HasTextAsync(DocumentCopy copy, int version, string text)
    {
        try
        {
            var snapshot = await RequestAsync(copy.Path, version).ConfigureAwait(false);
            if (snapshot?.Text.CopyToString() != text)
            {
                return false;
            }

            Confirm(copy);
            return true;
        }
        catch (SnapshotVersionNotAvailableException)
        {
            return null;
        }
    }

    private async Task<ITextDocumentSnapshot?> ReadCopyAsync(string path, DocumentCopy copy, int? savingVersion, bool isLast)
    {
        if ((savingVersion ?? await FindVersionAsync(path).ConfigureAwait(false)) is not { } version)
        {
            return null;
        }

        bool isStarted;
        lock (sync)
        {
            isStarted = copy.IsStarted;
            if (isStarted && !copy.IsReliable(version))
            {
                return null;
            }
        }

        try
        {
            var snapshot = await ReceiveAsync(copy.Path, version, isStarted).ConfigureAwait(false);
            if (!String.Equals(snapshot?.Uri.LocalPath, path, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var isFirst = !isStarted && await IsFirstAsync(copy.Path, version).ConfigureAwait(false);
            bool isConfirmed;
            lock (sync)
            {
                if (isFirst)
                {
                    copy.Start(version);
                }

                if ((GetCopy(path) != copy) || !copy.IsReliable(version))
                {
                    return null;
                }

                isConfirmed = copy.IsConfirmed;
            }

            if (isFirst && !String.Equals(copy.Path, path, StringComparison.Ordinal))
            {
                Task request = RequestAsync(path, version).WaitAsync(ResponseLimit);
                await request.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }

            if (!isConfirmed)
            {
                var confirmation = ConfirmAsync(path, copy, version);
                if ((savingVersion is null) && !isLast && !await confirmation.ConfigureAwait(false))
                {
                    return null;
                }
            }

            return snapshot;
        }
        catch (Exception ex) when (ex is SnapshotVersionNotAvailableException or TimeoutException)
        {
            return null;
        }
    }

    private async Task<int?> FindVersionAsync(string path)
    {
        var document = await FindAsync(path, CancellationToken.None).ConfigureAwait(false);
        return document is null ? null : GetVersion(document.Moniker);
    }

    private async Task<bool> IsFirstAsync(string path, int version)
    {
        try
        {
            await ReceiveAsync(path, version - 1, false).ConfigureAwait(false);
            return false;
        }
        catch (SnapshotVersionNotAvailableException)
        {
            return true;
        }
    }

    private async Task<bool> ConfirmAsync(string path, DocumentCopy copy, int version)
    {
        if (await FindVersionAsync(path).ConfigureAwait(false) != version)
        {
            return false;
        }

        Confirm(copy);
        return true;
    }

    private async Task<ITextDocumentSnapshot?> ReceiveAsync(string path, int version, bool isStarted)
    {
        var request = RequestAsync(path, version);
        Task answer = isStarted ? request : Task.WhenAny(request, RequestAsync(path, 0));
        await answer.WaitAsync(ArrivalLimit).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        if (!request.IsCompleted)
        {
            await Task.WhenAny(request, RequestAsync(path, 0)).ConfigureAwait(false);
        }

        return await request.WaitAsync(ResponseLimit).ConfigureAwait(false);
    }

    private Task<ITextDocumentSnapshot?> RequestAsync(string path, int version)
    {
        var moniker = CreateUri(path, String.Create(CultureInfo.InvariantCulture, $"{VersionQuery}{version}"));
        return extensibility.Documents().GetTextDocumentSnapshotAsync(new DocumentSnapshot(moniker, true, false, true), CancellationToken.None);
    }

    private void Open(string path)
    {
        var copy = GetCopy(path);
        if (copy.IsOpen || copy.IsStarted)
        {
            Replace(path, true);
        }
        else
        {
            copy.IsOpen = true;
        }
    }

    private void Close(string path) => Replace(path, false);

    private void Confirm(DocumentCopy copy)
    {
        lock (sync)
        {
            copy.IsConfirmed = true;
        }
    }

    private void Discard(string path, DocumentCopy copy)
    {
        lock (sync)
        {
            if (GetCopy(path) == copy)
            {
                Replace(path, copy.IsOpen);
            }
        }
    }

    private void Replace(string path, bool isOpen)
    {
        var copy = GetCopy(path).Next(isOpen);
        for (var i = 0; (i < reservedPaths.Count) && reservedPaths.Contains(copy.Path); i++)
        {
            copy = copy.Next(isOpen);
        }

        copies[path] = copy;
    }

    private DocumentCopy GetCopy(string path)
    {
        reservedPaths.Add(path);
        if (!copies.TryGetValue(path, out var copy))
        {
            copy = new DocumentCopy(path);
            copies[path] = copy;
        }

        return copy;
    }
}

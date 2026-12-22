namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using System.Globalization;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Editor;
using Microsoft.VisualStudio.RpcContracts.Documents;

public sealed class OpenDocuments
{
    private static readonly TimeSpan ResponseLimit = TimeSpan.FromMilliseconds(100);

    private static readonly TimeSpan ArrivalLimit = TimeSpan.FromMilliseconds(500);

    private readonly VisualStudioExtensibility extensibility;

    private readonly Lock sync = new();

    private readonly Dictionary<string, DocumentCopy> copies = [];

    private Task? prepareTask;

    public OpenDocuments(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public Task OpenedAsync(string path)
    {
        lock (sync)
        {
            foreach (var copy in copies.Values)
            {
                copy.Open(path);
            }

            return prepareTask ??= extensibility.Editor().EditAsync(static _ => { }, CancellationToken.None);
        }
    }

    public void Closed(string path)
    {
        lock (sync)
        {
            foreach (var copy in copies.Values)
            {
                copy.Close(path);
            }
        }
    }

    public void Renamed(string oldPath, string newPath)
    {
        lock (sync)
        {
            foreach (var copy in copies.Values)
            {
                copy.Rename(oldPath, newPath);
            }
        }
    }

    public async Task<DocumentSnapshot?> FindAsync(string path, CancellationToken cancellationToken)
    {
        var document = await extensibility.Documents().GetOpenDocumentAsync(new Uri(path), cancellationToken).ConfigureAwait(false);
        return document is { IsInitialized: true } ? document : null;
    }

    public Task<(ITextDocumentSnapshot? Snapshot, bool IsReliable)> ReadAsync(Uri moniker, ITextDocumentSnapshot? document, bool isSaving, CancellationToken cancellationToken) =>
        ReadCoreAsync(moniker, document, isSaving).WaitAsync(cancellationToken);

    private async Task<(ITextDocumentSnapshot? Snapshot, bool IsReliable)> ReadCoreAsync(Uri moniker, ITextDocumentSnapshot? document, bool isSaving)
    {
        try
        {
            var snapshot = document ?? await RequestAsync(moniker).WaitAsync(GetLimit(moniker.LocalPath)).ConfigureAwait(false);
            return (snapshot, (snapshot is null) || await VerifyAsync(snapshot, isSaving).ConfigureAwait(false));
        }
        catch (Exception ex) when (ex is SnapshotVersionNotAvailableException or TimeoutException)
        {
            return (null, false);
        }
    }

    private async Task<bool> VerifyAsync(ITextDocumentSnapshot snapshot, bool isSaving)
    {
        var copy = GetCopy(snapshot);
        if (!await CheckAsync(copy, snapshot).ConfigureAwait(false))
        {
            return false;
        }

        if (copy.IsReliable)
        {
            return true;
        }

        var confirmation = ConfirmAsync(copy);
        return isSaving || await confirmation.ConfigureAwait(false);
    }

    private async Task<bool> CheckAsync(DocumentCopy copy, ITextDocumentSnapshot snapshot)
    {
        var verified = await GetVerifiedVersionAsync(snapshot, copy.VerifiedVersion).ConfigureAwait(false);
        lock (sync)
        {
            copy.Update(snapshot, verified);
            return (verified == snapshot.RpcContract.Version) && !copy.IsForeign;
        }
    }

    private async Task<bool> ConfirmAsync(DocumentCopy copy)
    {
        var document = await FindAsync(copy.Path, CancellationToken.None).ConfigureAwait(false);
        if (document is null)
        {
            return false;
        }

        try
        {
            var latest = await RequestAsync(document.Moniker).WaitAsync(ArrivalLimit).ConfigureAwait(false);
            if ((latest is null) || !copy.Contains(latest) || !await CheckAsync(copy, latest).ConfigureAwait(false))
            {
                return false;
            }

            lock (sync)
            {
                copy.Update(latest, DocumentCopy.AllVersions);
            }

            return true;
        }
        catch (Exception ex) when (ex is SnapshotVersionNotAvailableException or TimeoutException)
        {
            return false;
        }
    }

    private async Task<int> GetVerifiedVersionAsync(ITextDocumentSnapshot snapshot, int verified)
    {
        var version = snapshot.RpcContract.Version;
        for (var i = version - 1; i > verified; i--)
        {
            try
            {
                await WaitForVersionAsync(snapshot, i).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
                return verified > 0 ? verified : i - 1;
            }
            catch (SnapshotVersionNotAvailableException)
            {
                return verified > 0 ? verified : version;
            }
        }

        return version;
    }

    private async Task WaitForVersionAsync(ITextDocumentSnapshot snapshot, int version)
    {
        var request = RequestAsync(CreateMoniker(snapshot.Uri, version));
        try
        {
            await request.WaitAsync(ResponseLimit).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            await RequestAsync(CreateMoniker(snapshot.Uri, snapshot.RpcContract.Version)).ConfigureAwait(false);
            await request.WaitAsync(ResponseLimit).ConfigureAwait(false);
        }
    }

    private DocumentCopy GetCopy(ITextDocumentSnapshot snapshot)
    {
        var path = snapshot.Uri.LocalPath;
        lock (sync)
        {
            if (!copies.TryGetValue(path, out var copy) || !copy.Contains(snapshot))
            {
                copy = new DocumentCopy(path, snapshot);
                copies[path] = copy;
            }

            return copy;
        }
    }

    private TimeSpan GetLimit(string path)
    {
        lock (sync)
        {
            return copies.TryGetValue(path, out var copy) && !copy.IsReliable ? ArrivalLimit : Timeout.InfiniteTimeSpan;
        }
    }

    private Task<ITextDocumentSnapshot?> RequestAsync(Uri moniker) =>
        extensibility.Documents().GetTextDocumentSnapshotAsync(new DocumentSnapshot(moniker, true, false, true), CancellationToken.None);

    private static Uri CreateMoniker(Uri uri, int version) =>
        new UriBuilder(uri) { Query = String.Create(CultureInfo.InvariantCulture, $"{DocumentSnapshot.DocumentVersionUriQueryPartName}={version}") }.Uri;
}

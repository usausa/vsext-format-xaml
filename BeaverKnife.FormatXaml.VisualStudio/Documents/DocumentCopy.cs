namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility.Editor;

internal sealed class DocumentCopy
{
    public const int AllVersions = Int32.MaxValue;

    private ITextDocumentSnapshot snapshot;

    private string? owner;

    private bool isClosed;

    public DocumentCopy(string path, ITextDocumentSnapshot snapshot)
    {
        this.snapshot = snapshot;
        owner = path;
        Path = path;
    }

    public string Path { get; }

    public int VerifiedVersion { get; private set; }

    public bool IsForeign => !IsOwner(Path);

    public bool IsReliable => (VerifiedVersion == AllVersions) && !IsForeign;

    public bool Contains(ITextDocumentSnapshot other)
    {
        try
        {
            _ = other.TranslatePositionTo(new TextPosition(snapshot, 0), TextPositionTrackingMode.Backward);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public void Update(ITextDocumentSnapshot latest, int verifiedVersion)
    {
        if (latest.RpcContract.Version > snapshot.RpcContract.Version)
        {
            snapshot = latest;
        }

        VerifiedVersion = Math.Max(VerifiedVersion, verifiedVersion);
    }

    public void Open(string path)
    {
        if (IsOwner(path))
        {
            owner = isClosed ? path : null;
            isClosed = false;
        }
    }

    public void Close(string path)
    {
        if (IsOwner(path))
        {
            isClosed = true;
        }
    }

    public void Rename(string oldPath, string newPath)
    {
        if (IsOwner(oldPath))
        {
            owner = newPath;
        }
    }

    private bool IsOwner(string path) => String.Equals(owner, path, StringComparison.OrdinalIgnoreCase);
}

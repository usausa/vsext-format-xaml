namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using Microsoft.VisualStudio.Extensibility.Editor;

public sealed class DocumentText
{
    internal DocumentText(DocumentCopy copy, ITextDocumentSnapshot snapshot)
    {
        Copy = copy;
        Snapshot = snapshot;
    }

    public ITextDocumentSnapshot Snapshot { get; }

    internal DocumentCopy Copy { get; }
}

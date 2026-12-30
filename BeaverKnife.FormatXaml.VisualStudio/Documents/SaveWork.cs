namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

public sealed class SaveWork
{
    private const int Running = 0;

    private const int Editing = 1;

    private const int Completed = 2;

    private const int Abandoned = 3;

    private int state;

    public SaveWork(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public FormatTrace Trace { get; } = new();

    public bool TryBeginEdit() => Interlocked.CompareExchange(ref state, Editing, Running) == Running;

    public bool TryAbandon() => Interlocked.CompareExchange(ref state, Abandoned, Running) == Running;

    public void Abandon() => Interlocked.Exchange(ref state, Abandoned);

    public bool Complete() => Interlocked.Exchange(ref state, Completed) == Abandoned;
}

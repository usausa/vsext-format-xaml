namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

internal sealed class SaveWork
{
    private const int Running = 0;

    private const int Completed = 1;

    private const int Abandoned = 2;

    private int state;

    public SaveWork(string path)
    {
        Path = path;
    }

    public string Path { get; }

    public FormatTrace Trace { get; } = new();

    public void Abandon() => Interlocked.CompareExchange(ref state, Abandoned, Running);

    public bool Complete() => Interlocked.CompareExchange(ref state, Completed, Running) == Abandoned;
}

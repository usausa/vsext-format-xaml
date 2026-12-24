namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

internal sealed class DocumentCopy
{
    private readonly string documentPath;

    private readonly int index;

    private int? firstVersion;

    public DocumentCopy(string documentPath)
        : this(documentPath, 0)
    {
    }

    private DocumentCopy(string documentPath, int index)
    {
        this.documentPath = documentPath;
        this.index = index;
        Path = CreatePath(documentPath, index);
    }

    public string Path { get; }

    public bool IsOpen { get; set; }

    public bool IsConfirmed { get; set; }

    public bool IsStarted => firstVersion is not null;

    public bool IsReliable(int version) => IsConfirmed || (firstVersion == version);

    public void Start(int version) => firstVersion ??= version;

    public DocumentCopy Next(bool isOpen) => new(documentPath, index + 1) { IsOpen = isOpen };

    private static string CreatePath(string path, int index)
    {
        var characters = path.ToCharArray();
        for (var i = characters.Length - 1; (i >= 0) && (index > 0); i--)
        {
            if (Char.IsAsciiLetter(characters[i]))
            {
                characters[i] ^= (index & 1) != 0 ? ' ' : '\0';
                index >>= 1;
            }
        }

        return new string(characters);
    }
}

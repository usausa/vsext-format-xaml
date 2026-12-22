namespace BeaverKnife.FormatXaml.Core.Files;

public sealed record ProjectFile(string Path, string? LinkPath, string ProjectDirectory)
{
    public string DisplayPath => String.IsNullOrEmpty(LinkPath) ? Path : System.IO.Path.GetFullPath(LinkPath, ProjectDirectory);
}

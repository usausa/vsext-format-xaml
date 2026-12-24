namespace BeaverKnife.FormatXaml.Core.Files;

public static class TargetFiles
{
    private const FileAttributes MissingFile = (FileAttributes)(-1);

    public static bool IsTarget(string path) =>
        path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase);

    public static TargetSelection Select(IEnumerable<ProjectFile> files, string? folder, IEnumerable<string> roots) =>
        Select(files, folder, roots, IsLink);

    internal static TargetSelection Select(IEnumerable<ProjectFile> files, string? folder, IEnumerable<string> roots, Func<string, bool> isLink)
    {
        var folderPrefix = folder is null ? null : AddSeparator(folder);
        var rootPrefixes = roots.Select(AddSeparator).ToList();
        var targets = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var outside = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var links = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!IsTarget(file.Path) || ((folderPrefix is not null) && !IsUnder(file.DisplayPath, folderPrefix)))
            {
                continue;
            }

            var path = Path.GetFullPath(file.Path);
            (rootPrefixes.Exists(x => IsUnder(path, x) && !HasLink(path, x)) ? targets : outside).Add(path);
        }

        return new TargetSelection([.. targets], [.. outside]);

        bool HasLink(string path, string prefix)
        {
            for (var current = path; current.Length > prefix.Length; current = Path.GetDirectoryName(current)!)
            {
                if (!links.TryGetValue(current, out var link))
                {
                    link = isLink(current);
                    links[current] = link;
                }

                if (link)
                {
                    return true;
                }
            }

            return false;
        }
    }

    private static string AddSeparator(string directory)
    {
        var path = Path.GetFullPath(directory);
        return Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }

    private static bool IsUnder(string path, string prefix) => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);

    private static bool IsLink(string path)
    {
        var attributes = new FileInfo(path).Attributes;
        return (attributes != MissingFile) && ((attributes & FileAttributes.ReparsePoint) != 0);
    }
}

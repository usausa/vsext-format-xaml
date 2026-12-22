namespace BeaverKnife.FormatXaml.Core.Files;

public static class TargetFiles
{
    public static bool IsTarget(string path) =>
        path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".axaml", StringComparison.OrdinalIgnoreCase);

    public static TargetSelection Select(IEnumerable<ProjectFile> files, string? folder, IEnumerable<string> roots)
    {
        var folderPrefix = folder is null ? null : AddSeparator(folder);
        var rootPrefixes = roots.Select(AddSeparator).ToList();
        var targets = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var outside = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!IsTarget(file.Path) || ((folderPrefix is not null) && !IsUnder(file.DisplayPath, folderPrefix)))
            {
                continue;
            }

            var path = Path.GetFullPath(file.Path);
            (rootPrefixes.Exists(x => IsUnder(path, x)) ? targets : outside).Add(path);
        }

        return new TargetSelection([.. targets], [.. outside]);
    }

    private static string AddSeparator(string directory)
    {
        var path = Path.GetFullPath(directory);
        return Path.EndsInDirectorySeparator(path) ? path : path + Path.DirectorySeparatorChar;
    }

    private static bool IsUnder(string path, string prefix) => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
}

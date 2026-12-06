namespace BeaverKnife.FormatXaml.Tools.Files;

internal static class PathDisplay
{
    public static string ToDisplay(string fullPath, string currentDirectory)
    {
        var relative = Path.GetRelativePath(currentDirectory, fullPath);
        var outside = Path.IsPathRooted(relative) ||
                      (relative == "..") ||
                      relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        var path = outside ? fullPath : relative;
        return path.Replace('\\', '/');
    }
}

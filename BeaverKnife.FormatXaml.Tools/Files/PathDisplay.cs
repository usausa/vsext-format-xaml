namespace BeaverKnife.FormatXaml.Tools.Files;

using BeaverKnife.FormatXaml.Core.Diagnostics;

internal static class PathDisplay
{
    public static IReadOnlyList<Diagnostic> ToDisplay(IReadOnlyList<Diagnostic> diagnostics, string currentDirectory) =>
        diagnostics
            .Select(x => x.Location is { } location
                ? x with { Location = location with { Path = ToDisplay(Path.GetFullPath(location.Path, currentDirectory), currentDirectory) } }
                : x)
            .ToList();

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

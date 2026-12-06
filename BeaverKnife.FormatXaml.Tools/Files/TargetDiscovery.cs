namespace BeaverKnife.FormatXaml.Tools.Files;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;

internal sealed class TargetDiscovery
{
    private static readonly string[] Extensions = [".xaml", ".axaml"];

    private static readonly string[] ExcludedDirectories = [".git", "bin", "obj"];

    private readonly string currentDirectory;

    private readonly List<GlobPattern> excludes;

    private readonly StringComparison nameComparison;

    public TargetDiscovery(string currentDirectory, IEnumerable<string> excludes)
    {
        this.currentDirectory = currentDirectory;
        this.excludes = excludes.Select(static x => new GlobPattern(x)).ToList();
        nameComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    }

    public IReadOnlyList<string> Discover(IEnumerable<string> paths, ICollection<Diagnostic> diagnostics)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var files = new HashSet<string>(comparer);
        foreach (var path in paths)
        {
            var fullPath = Path.GetFullPath(path, currentDirectory);
            if (File.Exists(fullPath))
            {
                AddExplicitFile(fullPath, files, diagnostics);
            }
            else if (Directory.Exists(fullPath))
            {
                if (IsLink(fullPath))
                {
                    diagnostics.Add(CreateDiagnostic(DiagnosticCodes.NotWritable, "Symbolic links are not followed.", fullPath));
                    continue;
                }

                AddDirectory(fullPath, files, diagnostics);
            }
            else
            {
                diagnostics.Add(CreateDiagnostic(DiagnosticCodes.NoTarget, "The path does not exist.", fullPath));
            }
        }

        return files.OrderBy(x => PathDisplay.ToDisplay(x, currentDirectory), StringComparer.Ordinal).ToList();
    }

    private void AddExplicitFile(string fullPath, HashSet<string> files, ICollection<Diagnostic> diagnostics)
    {
        if (IsLink(fullPath))
        {
            diagnostics.Add(CreateDiagnostic(DiagnosticCodes.NotWritable, "Symbolic links are not followed.", fullPath));
        }
        else if (IsExcluded(fullPath))
        {
            diagnostics.Add(CreateDiagnostic(DiagnosticCodes.NoTarget, "The file is excluded by --exclude.", fullPath, DiagnosticSeverity.Warning));
        }
        else
        {
            files.Add(fullPath);
        }
    }

    private void AddDirectory(string root, HashSet<string> files, ICollection<Diagnostic> diagnostics)
    {
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            try
            {
                foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos())
                {
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    if (entry is DirectoryInfo)
                    {
                        if (!ExcludedDirectories.Any(x => String.Equals(x, entry.Name, nameComparison)) && !IsExcluded(entry.FullName))
                        {
                            pending.Push(entry.FullName);
                        }
                    }
                    else if (Extensions.Any(x => entry.Name.EndsWith(x, StringComparison.OrdinalIgnoreCase)) && !IsExcluded(entry.FullName))
                    {
                        files.Add(entry.FullName);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                diagnostics.Add(CreateDiagnostic(DiagnosticCodes.IoError, ex.Message, directory));
            }
        }
    }

    private bool IsExcluded(string fullPath)
    {
        if (excludes.Count == 0)
        {
            return false;
        }

        var path = PathDisplay.ToDisplay(fullPath, currentDirectory);
        return excludes.Any(x => x.IsMatch(path));
    }

    private static bool IsLink(string fullPath) => (File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) != 0;

    private Diagnostic CreateDiagnostic(string code, string message, string fullPath, DiagnosticSeverity severity = DiagnosticSeverity.Error) =>
        new(code, severity, message, null, null, null, null)
        {
            Location = new DiagnosticLocation(PathDisplay.ToDisplay(fullPath, currentDirectory), null, null)
        };
}

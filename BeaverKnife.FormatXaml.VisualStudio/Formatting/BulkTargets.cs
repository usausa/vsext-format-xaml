namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using System.Text.Json;

using BeaverKnife.FormatXaml.Core.Files;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.ProjectSystem.Query;

internal static class BulkTargets
{
    public static async Task<TargetSelection?> SelectAsync(VisualStudioExtensibility extensibility, BulkScope scope, IClientContext context, CancellationToken cancellationToken)
    {
        var activeProject = scope == BulkScope.Solution ? null : await context.GetActiveProjectAsync(cancellationToken).ConfigureAwait(false);
        var folder = scope == BulkScope.Folder ? GetSelectedPath(context) : null;
        if (((scope != BulkScope.Solution) && (activeProject is null)) || ((scope == BulkScope.Folder) && (folder is null)))
        {
            return null;
        }

        var workspaces = extensibility.Workspaces();
        var solutions = await workspaces.QuerySolutionAsync(
            static q => q.With(static x => x.Directory).With(static x => x.SolutionFolders.With(static f => f.Files.With(static i => i.Path))),
            cancellationToken).ConfigureAwait(false);
        var projects = await workspaces.QueryProjectsAsync(
            static q => q.With(static x => x.Path).With(static x => x.FilesEndingWith(".xaml", ".axaml").With(static f => new { f.Path, f.LinkPath, f.IsHidden })),
            cancellationToken).ConfigureAwait(false);

        var files = projects
            .Where(x => (activeProject is null) || String.Equals(x.Path, activeProject.Path, StringComparison.OrdinalIgnoreCase))
            .SelectMany(static x => x.Files.AsEnumerable().Where(static f => !f.IsHidden).Select(f => new ProjectFile(f.Path, f.LinkPath, GetDirectory(x))));
        if (scope == BulkScope.Solution)
        {
            files = files.Concat(solutions.SelectMany(static x => x.SolutionFolders).SelectMany(static x => x.Files).Select(static x => new ProjectFile(x.Path, null, string.Empty)));
        }

        var roots = solutions.Select(static x => x.Directory).Concat(projects.Select(GetDirectory)).Where(static x => !String.IsNullOrEmpty(x));
        return TargetFiles.Select(files, folder, roots);
    }

    private static string GetDirectory(IProjectSnapshot project) => Path.GetDirectoryName(project.Path) ?? string.Empty;

    private static string? GetSelectedPath(IClientContext context) =>
        context.TryGetValue(ClientContextKey.Shell.ActiveSelectionPath, out var value) && (value is not null) ? JsonSerializer.Deserialize<string>(value) : null;
}

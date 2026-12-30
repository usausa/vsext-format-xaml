namespace BeaverKnife.FormatXaml.Tools.Commands;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Files;
using BeaverKnife.FormatXaml.Tools.Files;
using BeaverKnife.FormatXaml.Tools.Reports;

internal sealed class FormatRunner
{
    public const string StandardInputPath = "-";

    private readonly CliEnvironment environment;

    public FormatRunner(CliEnvironment environment)
    {
        this.environment = environment;
    }

    public async Task<CliResult> RunAsync(FormatRequest request, CancellationToken cancellationToken)
    {
        var files = new List<FileResult>();
        var diagnostics = new List<Diagnostic>();
        try
        {
            if (request.StdinFileName is not null)
            {
                var fullPath = Path.GetFullPath(request.StdinFileName, environment.CurrentDirectory);
                var configuration = OptionsResolver.Resolve(fullPath);
                var output = request.Output == FormatOutput.StandardOutput ? FormatOutput.StandardOutput : FormatOutput.Report;
                if (configuration.IsExcluded)
                {
                    diagnostics.Add(CreateExcluded(fullPath, configuration));
                    if (output == FormatOutput.StandardOutput)
                    {
                        var path = PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory);
                        var content = await ReadStandardInputAsync(cancellationToken).ConfigureAwait(false);
                        files.Add(new FileResult(path, FileStatus.Unchanged, null, [], []) { Content = content });
                    }
                }
                else
                {
                    var content = await ReadStandardInputAsync(cancellationToken).ConfigureAwait(false);
                    var result = FileFormatter.Format(content, configuration, output == FormatOutput.StandardOutput, cancellationToken);
                    files.Add(CreateResult(fullPath, result, output, request.IncludeTextHash));
                }
            }
            else
            {
                var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
                var explicitFiles = request.Paths
                    .Select(x => Path.GetFullPath(x, environment.CurrentDirectory))
                    .Where(File.Exists)
                    .ToHashSet(comparer);
                var discovery = new TargetDiscovery(environment.CurrentDirectory, request.Excludes);
                foreach (var path in discovery.Discover(request.Paths, diagnostics))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var configuration = OptionsResolver.Resolve(path);
                    if (configuration.IsExcluded)
                    {
                        if (explicitFiles.Contains(path))
                        {
                            diagnostics.Add(CreateExcluded(path, configuration));
                        }

                        continue;
                    }

                    files.Add(ProcessFile(path, configuration, request.Output, request.IncludeTextHash, cancellationToken));
                }
            }

            if ((files.Count == 0) && (diagnostics.Count == 0))
            {
                diagnostics.Add(new Diagnostic(DiagnosticCodes.NoTarget, DiagnosticSeverity.Error, "No target files.", null, null, null, null));
            }
        }
        catch (OperationCanceledException)
        {
            diagnostics.Add(new Diagnostic(DiagnosticCodes.Canceled, DiagnosticSeverity.Error, "The operation was canceled.", null, null, null, null));
        }

        return new CliResult(request.Command, files, diagnostics);
    }

    private Task<byte[]> ReadStandardInputAsync(CancellationToken cancellationToken) =>
        Task.Run(environment.ReadStandardInput, CancellationToken.None).WaitAsync(cancellationToken);

    public static int GetExitCode(CliResult result)
    {
        if (result.IsCanceled)
        {
            return ExitCodes.Canceled;
        }

        if (result.HasErrors)
        {
            return ExitCodes.Error;
        }

        return (result.Command == CommandNames.Check) && (result.Count(FileStatus.NeedsFormatting) > 0) ? ExitCodes.Differences : ExitCodes.Success;
    }

    private Diagnostic CreateExcluded(string fullPath, ResolvedConfiguration configuration)
    {
        var configurationPath = PathDisplay.ToDisplay(configuration.ConfigurationPath!, environment.CurrentDirectory);
        return new Diagnostic(DiagnosticCodes.NoTarget, DiagnosticSeverity.Warning, $"The file is excluded by {configurationPath}.", null, null, null, null)
        {
            Location = new DiagnosticLocation(PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory), null, null)
        };
    }

    private FileResult ProcessFile(string fullPath, ResolvedConfiguration configuration, FormatOutput output, bool includeTextHash, CancellationToken cancellationToken)
    {
        var result = output == FormatOutput.Write
            ? FileFormatter.FormatAndWrite(fullPath, configuration, cancellationToken)
            : FileFormatter.Format(fullPath, configuration, output == FormatOutput.StandardOutput, cancellationToken);
        return CreateResult(fullPath, result, output, includeTextHash);
    }

    private FileResult CreateResult(string fullPath, FileFormatResult result, FormatOutput output, bool includeTextHash)
    {
        var status = result.Status switch
        {
            FileFormatStatus.Unchanged => FileStatus.Unchanged,
            FileFormatStatus.Formatted => output == FormatOutput.Report ? FileStatus.NeedsFormatting : FileStatus.Formatted,
            _ => FileStatus.Error
        };
        return new FileResult(
            PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory),
            status,
            includeTextHash ? result.Source?.TextHash : null,
            PathDisplay.ToDisplay(result.Diagnostics, environment.CurrentDirectory),
            result.Edits)
        {
            Source = status == FileStatus.NeedsFormatting ? result.Source?.Text : null,
            SourceEncoding = result.Source?.Encoding,
            OutputEncoding = result.OutputEncoding,
            Content = output == FormatOutput.StandardOutput ? result.Content : null
        };
    }
}

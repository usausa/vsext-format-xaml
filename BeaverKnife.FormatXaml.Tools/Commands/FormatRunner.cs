namespace BeaverKnife.FormatXaml.Tools.Commands;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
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

    public CliResult Run(FormatRequest request, CancellationToken cancellationToken)
    {
        var files = new List<FileResult>();
        var diagnostics = new List<Diagnostic>();
        var overrides = CreateOverrides(request.Dialect);
        try
        {
            if (request.StdinFileName is not null)
            {
                var fullPath = Path.GetFullPath(request.StdinFileName, environment.CurrentDirectory);
                var configuration = OptionsResolver.Resolve(fullPath, overrides);
                var output = request.Output == FormatOutput.StandardOutput ? FormatOutput.StandardOutput : FormatOutput.Report;
                if (configuration.IsExcluded)
                {
                    diagnostics.Add(CreateExcluded(fullPath, configuration));
                    if (output == FormatOutput.StandardOutput)
                    {
                        var path = PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory);
                        files.Add(new FileResult(path, null, FileStatus.Unchanged, null, [], []) { Content = environment.ReadStandardInput() });
                    }
                }
                else
                {
                    files.Add(Process(fullPath, environment.ReadStandardInput(), configuration, output, request.IncludeTextHash, cancellationToken));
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
                    var configuration = OptionsResolver.Resolve(path, overrides);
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

            if ((files.Count == 0) && diagnostics.All(static x => x.Severity != DiagnosticSeverity.Error))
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

    private static Dictionary<string, string>? CreateOverrides(string? dialect) =>
        dialect is null ? null : new Dictionary<string, string> { [ConfigurationKeys.Dialect] = dialect };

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
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var diagnostic = new Diagnostic(DiagnosticCodes.IoError, DiagnosticSeverity.Error, ex.Message, null, null, null, null);
            return CreateError(fullPath, null, null, [diagnostic]);
        }

        return Process(fullPath, bytes, configuration, output, includeTextHash, cancellationToken);
    }

    private FileResult Process(string fullPath, byte[] bytes, ResolvedConfiguration configuration, FormatOutput output, bool includeTextHash, CancellationToken cancellationToken)
    {
        var document = SourceDocument.Decode(bytes, out var encodingDiagnostic);
        if (encodingDiagnostic is not null)
        {
            return CreateError(fullPath, null, null, [encodingDiagnostic]);
        }

        var hash = includeTextHash ? document.TextHash : null;

        if (configuration.Options is not { } options)
        {
            return CreateError(fullPath, null, hash, configuration.Diagnostics);
        }

        var result = XamlFormatter.Format(document.Text, options, cancellationToken);
        if (result.Status != FormatStatus.Success)
        {
            return CreateError(fullPath, options.Dialect, hash, result.Diagnostics);
        }

        var path = PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory);
        if (result.Edits.Count == 0)
        {
            var unchanged = new FileResult(path, options.Dialect, FileStatus.Unchanged, hash, [], []);
            return output == FormatOutput.StandardOutput ? unchanged with { Content = bytes } : unchanged;
        }

        if (output == FormatOutput.Report)
        {
            return new FileResult(path, options.Dialect, FileStatus.NeedsFormatting, hash, [], result.Edits) { Source = document.Text, SourceHasUtf8Bom = document.HasUtf8Bom };
        }

        var content = document.Encode(TextEdits.Apply(document.Text, result.Edits));
        if (output == FormatOutput.StandardOutput)
        {
            return new FileResult(path, options.Dialect, FileStatus.Formatted, hash, [], result.Edits) { Content = content };
        }

        var writeDiagnostic = SafeFileWriter.Write(fullPath, document.Bytes, content);
        return writeDiagnostic is null
            ? new FileResult(path, options.Dialect, FileStatus.Formatted, hash, [], result.Edits)
            : CreateError(fullPath, options.Dialect, hash, [writeDiagnostic]);
    }

    private FileResult CreateError(string fullPath, Core.Syntax.XamlDialect? dialect, string? hash, IReadOnlyList<Diagnostic> diagnostics) =>
        new(PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory), dialect, FileStatus.Error, hash, diagnostics, []);
}

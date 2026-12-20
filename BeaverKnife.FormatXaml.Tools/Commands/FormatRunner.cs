namespace BeaverKnife.FormatXaml.Tools.Commands;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Core.Formatting;
using BeaverKnife.FormatXaml.Core.Options;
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
                        files.Add(new FileResult(path, FileStatus.Unchanged, null, [], []) { Content = environment.ReadStandardInput() });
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
            return CreateError(fullPath, hash, document.Encoding, configuration.Diagnostics);
        }

        var result = XamlFormatter.Format(document.Text, options, cancellationToken);
        if (result.Status != FormatStatus.Success)
        {
            return CreateError(fullPath, hash, document.Encoding, result.Diagnostics);
        }

        var path = PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory);
        var encoding = options.Encoding ?? document.Encoding;
        var converted = encoding != document.Encoding;
        var edits = converted ? AddDeclarationEdit(document, encoding, result.Edits) : result.Edits;
        if (edits is null)
        {
            return CreateError(fullPath, hash, document.Encoding, [CreateInternalError("Generated edits are invalid.")]);
        }

        if ((edits.Count == 0) && !converted)
        {
            var unchanged = new FileResult(path, FileStatus.Unchanged, hash, [], []) { SourceEncoding = document.Encoding, OutputEncoding = encoding };
            return output == FormatOutput.StandardOutput ? unchanged with { Content = bytes } : unchanged;
        }

        byte[]? content = null;
        if ((output != FormatOutput.Report) || converted)
        {
            var text = TextEdits.Apply(document.Text, edits);
            content = SourceDocument.Encode(text, encoding);
            if (converted && !SourceDocument.IsEncoded(content, text, encoding))
            {
                return CreateError(fullPath, hash, document.Encoding, [CreateInternalError("The converted file cannot be read back.")]);
            }
        }

        var changed = new FileResult(path, FileStatus.Formatted, hash, [], edits) { SourceEncoding = document.Encoding, OutputEncoding = encoding };
        if (output == FormatOutput.Report)
        {
            return changed with { Status = FileStatus.NeedsFormatting, Source = document.Text };
        }

        if (output == FormatOutput.StandardOutput)
        {
            return changed with { Content = content };
        }

        var writeDiagnostic = SafeFileWriter.Write(fullPath, document.Bytes, content!);
        return writeDiagnostic is null ? changed : CreateError(fullPath, hash, document.Encoding, [writeDiagnostic]);
    }

    private static List<TextEdit>? AddDeclarationEdit(SourceDocument document, FileEncoding encoding, IEnumerable<TextEdit> edits)
    {
        var list = edits.ToList();
        if (document.CreateDeclarationEdit(encoding) is not { } declaration)
        {
            return list;
        }

        var index = list.FindIndex(x => x.Offset >= declaration.Offset);
        list.Insert(index < 0 ? list.Count : index, declaration);
        return TextEdits.IsValid(document.Text, list) ? list : null;
    }

    private static Diagnostic CreateInternalError(string message) =>
        new(DiagnosticCodes.InternalError, DiagnosticSeverity.Error, message, null, null, null, null);

    private FileResult CreateError(string fullPath, string? hash, FileEncoding? encoding, IReadOnlyList<Diagnostic> diagnostics) =>
        new(PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory), FileStatus.Error, hash, PathDisplay.ToDisplay(diagnostics, environment.CurrentDirectory), [])
        {
            SourceEncoding = encoding
        };
}

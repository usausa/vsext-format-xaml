namespace BeaverKnife.FormatXaml.Tools.Commands;

using System.CommandLine;
using System.CommandLine.Invocation;
using System.Globalization;
using System.Reflection;
using System.Text;

using BeaverKnife.FormatXaml.Core.Configuration;
using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.Tools.Files;
using BeaverKnife.FormatXaml.Tools.Migration;
using BeaverKnife.FormatXaml.Tools.Reports;

internal sealed class CliApplication
{
    private const string FormatText = "text";

    private const string FormatJson = "json";

    private const string FormatDiff = "diff";

    private const string FormatSarif = "sarif";

    private const string DiffUnavailable = "--format diff is only available with format --dry-run.";

    private const string SarifUnavailable = "--format sarif is only available with check.";

    private static readonly string[] Dialects = ["auto", "xml", "maui11", "avalonia"];

    private readonly CliEnvironment environment;

    private readonly Option<string> formatOption = new("--format")
    {
        Description = "Report format: text, json, diff or sarif.",
        DefaultValueFactory = static _ => FormatText
    };

    private readonly Option<string?> dialectOption = new("--dialect")
    {
        Description = "XAML dialect: auto, xml, maui11 or avalonia."
    };

    private readonly Option<string[]> excludeOption = new("--exclude")
    {
        Description = "Glob pattern of paths to exclude.",
        AllowMultipleArgumentsPerToken = false
    };

    private readonly Option<string?> stdinFileNameOption = new("--stdin-filename")
    {
        Description = "Path used for configuration when reading from stdin ('-')."
    };

    private readonly Option<bool> dryRunOption = new("--dry-run")
    {
        Description = "Report changes without writing files."
    };

    private readonly Option<bool> writeOption = new("--write")
    {
        Description = "Write formatted files."
    };

    private readonly Option<bool> stdoutOption = new("--stdout")
    {
        Description = "Write the formatted text to stdout. Requires '-' as the path."
    };

    private readonly Argument<string[]> pathsArgument = new("paths")
    {
        Description = "Files or directories. Use '-' to read from stdin.",
        Arity = ArgumentArity.ZeroOrMore
    };

    private readonly Argument<string> configPathArgument = new("path")
    {
        Description = "Target file path."
    };

    private readonly Argument<string> settingsPathArgument = new("path")
    {
        Description = "Settings.XamlStyler file path."
    };

    private readonly Option<string?> outputOption = new("--output")
    {
        Description = "Write the configuration to a new file."
    };

    private readonly RootCommand rootCommand;

    public CliApplication(CliEnvironment environment)
    {
        this.environment = environment;

        formatOption.AcceptOnlyFromAmong(FormatText, FormatJson, FormatDiff, FormatSarif);
        dialectOption.AcceptOnlyFromAmong(Dialects);

        var checkCommand = new Command(CommandNames.Check, "Check whether files need formatting.");
        AddFormatSymbols(checkCommand);
        checkCommand.SetAction((parseResult, token) => Task.FromResult(RunFormat(parseResult, CommandNames.Check, token)));

        var formatCommand = new Command(CommandNames.Format, "Format files.");
        AddFormatSymbols(formatCommand);
        formatCommand.Add(dryRunOption);
        formatCommand.Add(writeOption);
        formatCommand.Add(stdoutOption);
        formatCommand.SetAction((parseResult, token) => Task.FromResult(RunFormat(parseResult, CommandNames.Format, token)));

        var showCommand = new Command("show", "Show the resolved configuration for a file.")
        {
            configPathArgument,
            formatOption,
            dialectOption
        };
        showCommand.SetAction((parseResult, _) => Task.FromResult(RunConfigShow(parseResult)));

        var migrateCommand = new Command(CommandNames.Migrate, "Convert Settings.XamlStyler to .format-xaml.json.")
        {
            settingsPathArgument,
            outputOption,
            formatOption
        };
        migrateCommand.SetAction((parseResult, _) => Task.FromResult(RunConfigMigrate(parseResult)));

        var configCommand = new Command(CommandNames.Config, "Configuration commands.")
        {
            showCommand,
            migrateCommand
        };

        rootCommand = new RootCommand("Format XAML.")
        {
            checkCommand,
            formatCommand,
            configCommand
        };
        foreach (var option in rootCommand.Options.OfType<VersionOption>())
        {
            option.Action = new VersionAction();
        }
    }

    public static string ToolVersion { get; } = GetToolVersion();

    public async Task<int> RunAsync(string[] args, CancellationToken cancellationToken)
    {
        var parseResult = rootCommand.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            return WriteArgumentErrors(parseResult, parseResult.Errors.Select(static x => x.Message));
        }

        var configuration = new InvocationConfiguration
        {
            Output = environment.Output,
            Error = environment.Error,
            EnableDefaultExceptionHandler = false,
            ProcessTerminationTimeout = null
        };
        return await parseResult.InvokeAsync(configuration, cancellationToken).ConfigureAwait(false);
    }

    private static string GetToolVersion()
    {
        var version = typeof(CliApplication).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var index = version.IndexOf('+', StringComparison.Ordinal);
        return index < 0 ? version : version[..index];
    }

    private void AddFormatSymbols(Command command)
    {
        command.Add(pathsArgument);
        command.Add(formatOption);
        command.Add(dialectOption);
        command.Add(excludeOption);
        command.Add(stdinFileNameOption);
    }

    private int RunFormat(ParseResult parseResult, string command, CancellationToken cancellationToken)
    {
        var paths = parseResult.GetValue(pathsArgument) ?? [];
        var format = parseResult.GetValue(formatOption) ?? FormatText;
        var stdinFileName = parseResult.GetValue(stdinFileNameOption);
        var dryRun = parseResult.GetValue(dryRunOption);
        var write = parseResult.GetValue(writeOption);
        var stdout = parseResult.GetValue(stdoutOption);
        var formatSpecified = parseResult.GetResult(formatOption) is { Implicit: false };

        var errors = ValidateFormat(command, paths, format, formatSpecified, stdinFileName, dryRun, write, stdout);
        if (errors.Count > 0)
        {
            return WriteArgumentErrors(parseResult, errors);
        }

        var request = new FormatRequest(
            command,
            paths.Length == 0 ? ["."] : paths,
            write ? FormatOutput.Write : stdout ? FormatOutput.StandardOutput : FormatOutput.Report,
            parseResult.GetValue(dialectOption),
            parseResult.GetValue(excludeOption) ?? [],
            stdinFileName,
            format == FormatJson);
        var result = new FormatRunner(environment).Run(request, cancellationToken);

        if (stdout)
        {
            TextReportWriter.WriteErrors(environment.Error, result);
            if (!result.HasErrors && (result.Files is [{ Content: { } content }]))
            {
                environment.WriteStandardOutput(content);
            }

            return FormatRunner.GetExitCode(result);
        }

        var exitCode = FormatRunner.GetExitCode(result);
        switch (format)
        {
            case FormatJson:
                JsonReportWriter.Write(environment.Output, result, ToolVersion);
                break;
            case FormatDiff:
                DiffReportWriter.Write(environment.Output, result);
                TextReportWriter.WriteErrors(environment.Error, result);
                break;
            case FormatSarif:
                SarifReportWriter.Write(environment.Output, result, environment.CurrentDirectory, exitCode, ToolVersion);
                break;
            default:
                TextReportWriter.Write(environment.Output, result);
                break;
        }

        return exitCode;
    }

    private static List<string> ValidateFormat(string command, string[] paths, string format, bool formatSpecified, string? stdinFileName, bool dryRun, bool write, bool stdout)
    {
        var errors = new List<string>();
        var isFormat = command == CommandNames.Format;
        var modes = (dryRun ? 1 : 0) + (write ? 1 : 0) + (stdout ? 1 : 0);
        if (isFormat && (modes != 1))
        {
            errors.Add("Specify one of --dry-run, --write or --stdout.");
        }

        if ((format == FormatDiff) && !(isFormat && dryRun))
        {
            errors.Add(DiffUnavailable);
        }

        if ((format == FormatSarif) && (command != CommandNames.Check))
        {
            errors.Add(SarifUnavailable);
        }

        if (stdout && formatSpecified)
        {
            errors.Add("--format cannot be used with --stdout.");
        }

        foreach (var path in paths.Where(static x => (x.Length > 1) && x.StartsWith('-')))
        {
            errors.Add(String.Format(CultureInfo.InvariantCulture, "Unrecognized option '{0}'.", path));
        }

        var usesStdin = paths.Contains(FormatRunner.StandardInputPath, StringComparer.Ordinal);
        if (usesStdin)
        {
            if (paths.Length != 1)
            {
                errors.Add("'-' cannot be combined with other paths.");
            }

            if (stdinFileName is null)
            {
                errors.Add("--stdin-filename is required when reading from stdin.");
            }

            if (write)
            {
                errors.Add("--write cannot be used with stdin.");
            }
        }
        else
        {
            if (stdinFileName is not null)
            {
                errors.Add("--stdin-filename requires '-' as the path.");
            }

            if (stdout)
            {
                errors.Add("--stdout requires '-' as the path.");
            }
        }

        return errors;
    }

    private static string? ValidateConfigFormat(string format) => format switch
    {
        FormatDiff => DiffUnavailable,
        FormatSarif => SarifUnavailable,
        _ => null
    };

    private int RunConfigShow(ParseResult parseResult)
    {
        var path = parseResult.GetValue(configPathArgument)!;
        var format = parseResult.GetValue(formatOption) ?? FormatText;
        if (ValidateConfigFormat(format) is { } error)
        {
            return WriteArgumentErrors(parseResult, [error]);
        }

        var dialect = parseResult.GetValue(dialectOption);
        var overrides = dialect is null ? null : new Dictionary<string, string> { [ConfigurationKeys.Dialect] = dialect };
        var fullPath = Path.GetFullPath(path, environment.CurrentDirectory);
        var resolved = OptionsResolver.Resolve(fullPath, overrides);
        var configuration = resolved with
        {
            Values = resolved.Values
                .Select(x => x.Path is null ? x : x with { Path = PathDisplay.ToDisplay(x.Path, environment.CurrentDirectory) })
                .ToList(),
            ConfigurationPath = resolved.ConfigurationPath is null ? null : PathDisplay.ToDisplay(resolved.ConfigurationPath, environment.CurrentDirectory)
        };
        var displayPath = PathDisplay.ToDisplay(fullPath, environment.CurrentDirectory);

        if (format == FormatJson)
        {
            JsonReportWriter.WriteConfiguration(environment.Output, displayPath, configuration, configuration.Diagnostics, ToolVersion);
        }
        else
        {
            TextReportWriter.WriteConfiguration(environment.Output, configuration, configuration.Diagnostics);
        }

        return configuration.Diagnostics.Any(static x => x.Severity == DiagnosticSeverity.Error) ? ExitCodes.Error : ExitCodes.Success;
    }

    private int RunConfigMigrate(ParseResult parseResult)
    {
        var format = parseResult.GetValue(formatOption) ?? FormatText;
        if (ValidateConfigFormat(format) is { } error)
        {
            return WriteArgumentErrors(parseResult, [error]);
        }

        var path = Path.GetFullPath(parseResult.GetValue(settingsPathArgument)!, environment.CurrentDirectory);
        var source = PathDisplay.ToDisplay(path, environment.CurrentDirectory);
        var diagnostics = new List<Diagnostic>();
        var entries = XamlStylerReader.Read(path, source, diagnostics);
        var result = entries is null ? null : XamlStylerMigrator.Migrate(entries, source);
        diagnostics.AddRange(result?.Diagnostics ?? []);

        string? output = null;
        if ((parseResult.GetValue(outputOption) is { } outputPath) && (result?.Configuration is { } configuration))
        {
            var fullOutputPath = Path.GetFullPath(outputPath, environment.CurrentDirectory);
            output = PathDisplay.ToDisplay(fullOutputPath, environment.CurrentDirectory);
            if (WriteNewFile(fullOutputPath, ConfigurationJsonWriter.ToText(configuration)) is { } message)
            {
                diagnostics.Add(XamlStylerReader.CreateError(DiagnosticCodes.NotWritable, message, output, null));
                output = null;
            }
        }

        if (format == FormatJson)
        {
            JsonReportWriter.WriteMigration(environment.Output, source, output, result, diagnostics, ToolVersion);
        }
        else
        {
            TextReportWriter.WriteMigration(environment.Output, output, result, diagnostics);
        }

        return diagnostics.Any(static x => x.Severity == DiagnosticSeverity.Error) ? ExitCodes.Error : ExitCodes.Success;
    }

    private static string? WriteNewFile(string path, string content)
    {
        if (File.Exists(path))
        {
            return "The file already exists.";
        }

        try
        {
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(new UTF8Encoding(false).GetBytes(content));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    private int WriteArgumentErrors(ParseResult parseResult, IEnumerable<string> messages)
    {
        var diagnostics = messages
            .Select(static x => new Diagnostic(DiagnosticCodes.InvalidArgument, DiagnosticSeverity.Error, x, null, null, null, null))
            .ToList();
        var command = parseResult.CommandResult.Command.Name;
        var format = GetFormat(parseResult);
        if ((format == FormatSarif) && (command == CommandNames.Check))
        {
            SarifReportWriter.Write(environment.Output, new CliResult(command, [], diagnostics), environment.CurrentDirectory, ExitCodes.Error, ToolVersion);
            return ExitCodes.Error;
        }

        if (format == FormatJson)
        {
            if (command is CommandNames.Check or CommandNames.Format)
            {
                JsonReportWriter.Write(environment.Output, new CliResult(command, [], diagnostics), ToolVersion);
                return ExitCodes.Error;
            }

            if (command == "show")
            {
                JsonReportWriter.WriteConfiguration(environment.Output, null, null, diagnostics, ToolVersion);
                return ExitCodes.Error;
            }

            if (command == CommandNames.Migrate)
            {
                JsonReportWriter.WriteMigration(environment.Output, null, null, null, diagnostics, ToolVersion);
                return ExitCodes.Error;
            }
        }

        TextReportWriter.WriteDiagnostics(environment.Error, diagnostics, null);
        return ExitCodes.Error;
    }

    private string? GetFormat(ParseResult parseResult) =>
        parseResult.GetResult(formatOption)?.Tokens is [{ Value: var value }] ? value : null;

    private sealed class VersionAction : SynchronousCommandLineAction
    {
        public override int Invoke(ParseResult parseResult)
        {
            parseResult.InvocationConfiguration.Output.WriteLine(ToolVersion);
            return ExitCodes.Success;
        }
    }
}

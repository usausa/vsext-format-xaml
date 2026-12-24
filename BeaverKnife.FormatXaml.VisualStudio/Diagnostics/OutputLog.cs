namespace BeaverKnife.FormatXaml.VisualStudio.Diagnostics;

using System.Diagnostics;
using System.Globalization;
using System.Text;

using BeaverKnife.FormatXaml.Core.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;
using BeaverKnife.FormatXaml.VisualStudio.Resources;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Documents;

public sealed class OutputLog : IDisposable
{
    private readonly VisualStudioExtensibility extensibility;

    private readonly Lock sync = new();

    private Task<OutputChannel>? channelTask;

    private OutputChannel? channel;

    private TextWriter? writer;

    public OutputLog(VisualStudioExtensibility extensibility)
    {
        this.extensibility = extensibility;
    }

    public void Dispose()
    {
        lock (sync)
        {
            channel?.Dispose();
        }
    }

    public async Task WriteAsync(string message)
    {
        var line = String.Format(CultureInfo.InvariantCulture, "[{0:HH:mm:ss.fff}] {1}", DateTime.Now, message);
        try
        {
            var output = await GetWriterAsync().ConfigureAwait(false);
            await output.WriteLineAsync(line).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Debug.WriteLine($"{line}: {ex.Message}");
        }
    }

    public Task WriteOutcomeAsync(string trigger, string path, FormatOutcome outcome, TimeSpan elapsed, FormatTrace trace)
    {
        var builder = new StringBuilder();
        builder.Append(CultureInfo.InvariantCulture, $"{trigger} {path}: ");
        switch (outcome.Kind)
        {
            case FormatOutcomeKind.Formatted:
                builder.Append(CultureInfo.InvariantCulture, $"formatted ({outcome.EditCount} edits{(outcome.LeftUnsaved ? ", not saved" : string.Empty)})");
                break;
            case FormatOutcomeKind.Unchanged:
                builder.Append("unchanged");
                break;
            case FormatOutcomeKind.Skipped:
                builder.Append("skipped (").Append(outcome.Message).Append(')');
                break;
            default:
                builder.Append("failed");
                break;
        }

        builder.Append(CultureInfo.InvariantCulture, $" {(long)elapsed.TotalMilliseconds} ms [{trace}]");
        foreach (var diagnostic in outcome.Diagnostics)
        {
            builder.AppendLine().Append("    ").Append(FormatDiagnostic(path, diagnostic));
        }

        return WriteAsync(builder.ToString());
    }

    public static string FormatDiagnostic(string path, Diagnostic diagnostic)
    {
        var location = diagnostic.Location is { } explicitLocation
            ? FormatLocation(explicitLocation.Path, explicitLocation.Line, explicitLocation.Column)
            : FormatLocation(path, diagnostic.Line, diagnostic.Column);
        var severity = diagnostic.Severity switch
        {
            DiagnosticSeverity.Info => "info",
            DiagnosticSeverity.Warning => "warning",
            _ => "error"
        };
        return String.Format(CultureInfo.InvariantCulture, "{0}: {1} {2}: {3}", location, severity, diagnostic.Code, diagnostic.Message);
    }

    private static string FormatLocation(string path, int? line, int? column) =>
        (line, column) switch
        {
            (null, _) => path,
            (_, null) => String.Format(CultureInfo.InvariantCulture, "{0}({1})", path, line),
            _ => String.Format(CultureInfo.InvariantCulture, "{0}({1},{2})", path, line, column)
        };

    private async Task<TextWriter> GetWriterAsync()
    {
        Task<OutputChannel> task;
        lock (sync)
        {
            task = channelTask ??= extensibility.Views().Output.CreateOutputChannelAsync(Strings.OutputChannelName, CancellationToken.None);
        }

        var created = await task.ConfigureAwait(false);
        lock (sync)
        {
            channel ??= created;
            return writer ??= TextWriter.Synchronized(created.Writer);
        }
    }
}

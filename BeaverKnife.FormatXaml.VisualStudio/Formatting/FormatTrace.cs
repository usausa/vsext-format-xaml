namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using System.Diagnostics;
using System.Globalization;
using System.Text;

public sealed class FormatTrace
{
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();

    private readonly Lock sync = new();

    private readonly List<(string Phase, long Milliseconds)> phases = [];

    private string? current;

    private long started;

    public TimeSpan Elapsed
    {
        get
        {
            lock (sync)
            {
                return stopwatch.Elapsed;
            }
        }
    }

    public void Begin(string phase)
    {
        lock (sync)
        {
            var now = stopwatch.ElapsedMilliseconds;
            CompleteCurrent(now);
            current = phase;
            started = now;
        }
    }

    public void End()
    {
        lock (sync)
        {
            CompleteCurrent(stopwatch.ElapsedMilliseconds);
        }
    }

    public override string ToString()
    {
        lock (sync)
        {
            var builder = new StringBuilder();
            foreach (var (phase, milliseconds) in phases)
            {
                AppendSeparator(builder).Append(CultureInfo.InvariantCulture, $"{phase} {milliseconds} ms");
            }

            if (current is not null)
            {
                AppendSeparator(builder).Append(CultureInfo.InvariantCulture, $"{current} {stopwatch.ElapsedMilliseconds - started}+ ms");
            }

            return builder.ToString();
        }
    }

    private void CompleteCurrent(long now)
    {
        if (current is not null)
        {
            phases.Add((current, now - started));
            current = null;
        }
    }

    private static StringBuilder AppendSeparator(StringBuilder builder) => builder.Length > 0 ? builder.Append(", ") : builder;
}

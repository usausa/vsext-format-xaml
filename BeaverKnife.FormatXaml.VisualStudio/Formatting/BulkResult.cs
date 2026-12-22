namespace BeaverKnife.FormatXaml.VisualStudio.Formatting;

using System.Globalization;

internal sealed class BulkResult
{
    private int formatted;

    private int notSaved;

    private int unchanged;

    private int skipped;

    private int failed;

    public string? StopReason { get; set; }

    public void Add(FormatOutcome outcome)
    {
        switch (outcome.Kind)
        {
            case FormatOutcomeKind.Formatted:
                formatted++;
                notSaved += outcome.LeftUnsaved ? 1 : 0;
                break;
            case FormatOutcomeKind.Unchanged:
                unchanged++;
                break;
            case FormatOutcomeKind.Skipped:
                skipped++;
                break;
            default:
                failed++;
                break;
        }
    }

    public string CreateMessage()
    {
        var message = ToString();
        if (notSaved > 0)
        {
            message += Environment.NewLine + String.Format(CultureInfo.InvariantCulture, "Files with unsaved changes are formatted but not saved: {0}", notSaved);
        }

        if (failed > 0)
        {
            message += Environment.NewLine + "See the Error List for the failed files.";
        }

        return message;
    }

    public override string ToString()
    {
        var counts = String.Format(CultureInfo.InvariantCulture, "{0} formatted, {1} unchanged, {2} skipped, {3} failed", formatted, unchanged, skipped, failed);
        return StopReason is null ? counts : $"{StopReason} {counts}";
    }
}

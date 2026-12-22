namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
public sealed class FormatFolderCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.FormatXaml.VisualStudio.Commands.FormatFolderCommand.DisplayName%";

    private readonly BulkFormatter formatter;

    public FormatFolderCommand(VisualStudioExtensibility extensibility, BulkFormatter formatter)
        : base(extensibility)
    {
        this.formatter = formatter;
        DisableDuringExecution = true;
    }

    public override CommandConfiguration CommandConfiguration { get; } = new(DisplayNameKey)
    {
        EnabledWhen = ActivationConstraint.SolutionState(SolutionState.FullyLoaded)
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken) =>
        formatter.RunAsync(BulkScope.Folder, context, cancellationToken);
}

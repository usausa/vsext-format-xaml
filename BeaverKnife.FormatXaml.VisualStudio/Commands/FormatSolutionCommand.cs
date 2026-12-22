namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
public sealed class FormatSolutionCommand : Command
{
    private const string DisplayNameKey = "%BeaverKnife.FormatXaml.VisualStudio.Commands.FormatSolutionCommand.DisplayName%";

    private readonly BulkFormatter formatter;

    public FormatSolutionCommand(VisualStudioExtensibility extensibility, BulkFormatter formatter)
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
        formatter.RunAsync(BulkScope.Solution, context, cancellationToken);
}

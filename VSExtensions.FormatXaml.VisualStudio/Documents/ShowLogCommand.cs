namespace VSExtensions.FormatXaml.VisualStudio.Documents;

using System.Diagnostics.CodeAnalysis;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

[VisualStudioContribution]
public sealed class ShowLogCommand : Command
{
    private readonly SaveFormattingListener saveFormattingListener;

    public ShowLogCommand(VisualStudioExtensibility extensibility, SaveFormattingListener saveFormattingListener)
        : base(extensibility)
    {
        this.saveFormattingListener = saveFormattingListener;
    }

    [SuppressMessage("Globalization", "CA1303:Do not pass literals as localized parameters", Justification = "Resolved from string-resources.json.")]
    [SuppressMessage("ReSharper", "LocalizableElement", Justification = "Resolved from string-resources.json.")]
    public override CommandConfiguration CommandConfiguration => new("%VSExtensions.FormatXaml.VisualStudio.Documents.ShowLogCommand.DisplayName%")
    {
        Placements = [CommandPlacement.KnownPlacements.ToolsMenu]
    };

    public override Task ExecuteCommandAsync(IClientContext context, CancellationToken cancellationToken) =>
        saveFormattingListener.LogAsync("Command");
}

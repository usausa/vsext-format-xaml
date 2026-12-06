namespace BeaverKnife.FormatXaml.VisualStudio;

using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Documents;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

[VisualStudioContribution]
public sealed class ExtensionEntrypoint : Extension
{
    private readonly Lock sync = new();

    private OutputLog? outputLog;

    private DocumentFormatter? documentFormatter;

    private SaveFormattingListener? saveFormattingListener;

    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "BeaverKnife.FormatXaml",
            version: ExtensionAssemblyVersion,
            publisherName: "machi_pon",
            displayName: "Format XAML for Visual Studio",
            description: "XAML formatter for Visual Studio 2026.")
        {
            InstallationTargetVersion = "[18.12,19.0)",
            InstallationTargetArchitecture = VisualStudioArchitecture.Amd64
        },
        LoadedWhen = ActivationConstraint.Or(
            ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, DocumentFormatter.FileNamePattern),
            ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveSelectionFileName, DocumentFormatter.FileNamePattern),
            ActivationConstraint.SolutionState(SolutionState.Exists))
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        base.InitializeServices(serviceCollection);
        serviceCollection.AddSingleton(provider => GetOutputLog(provider.GetRequiredService<VisualStudioExtensibility>()));
        serviceCollection.AddSingleton(provider => GetDocumentFormatter(provider.GetRequiredService<VisualStudioExtensibility>()));
        serviceCollection.AddSingleton(provider => GetSaveFormattingListener(provider.GetRequiredService<VisualStudioExtensibility>()));
    }

    protected override async Task OnInitializedAsync(VisualStudioExtensibility extensibility, CancellationToken cancellationToken)
    {
        await base.OnInitializedAsync(extensibility, cancellationToken).ConfigureAwait(false);
        await GetSaveFormattingListener(extensibility).EnsureSubscribedAsync().ConfigureAwait(false);
        await GetOutputLog(extensibility).WriteAsync($"Loaded {ExtensionAssemblyVersion}").ConfigureAwait(false);
    }

    private OutputLog GetOutputLog(VisualStudioExtensibility extensibility)
    {
        lock (sync)
        {
            return outputLog ??= new OutputLog(extensibility);
        }
    }

    private DocumentFormatter GetDocumentFormatter(VisualStudioExtensibility extensibility)
    {
        lock (sync)
        {
            return documentFormatter ??= new DocumentFormatter(extensibility);
        }
    }

    private SaveFormattingListener GetSaveFormattingListener(VisualStudioExtensibility extensibility)
    {
        var formatter = GetDocumentFormatter(extensibility);
        var log = GetOutputLog(extensibility);
        lock (sync)
        {
            return saveFormattingListener ??= new SaveFormattingListener(extensibility, formatter, log);
        }
    }
}

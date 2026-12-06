namespace VSExtensions.FormatXaml.VisualStudio;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;

using VSExtensions.FormatXaml.VisualStudio.Documents;

[VisualStudioContribution]
public sealed class ExtensionEntrypoint : Extension
{
    private readonly Lock sync = new();

    private SaveFormattingListener? saveFormattingListener;

    public override ExtensionConfiguration ExtensionConfiguration => new()
    {
        Metadata = new(
            id: "VSExtensions.FormatXaml",
            version: ExtensionAssemblyVersion,
            publisherName: "machi_pon",
            displayName: "VSExtensions - Format XAML",
            description: "XAML formatter for Visual Studio 2026.")
        {
            InstallationTargetVersion = "[18.12,19.0)",
            InstallationTargetArchitecture = VisualStudioArchitecture.Amd64
        },
        LoadedWhen = ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, @"\.a?xaml$")
    };

    protected override void InitializeServices(IServiceCollection serviceCollection)
    {
        base.InitializeServices(serviceCollection);
        serviceCollection.AddSingleton(provider => GetSaveFormattingListener(provider.GetRequiredService<VisualStudioExtensibility>()));
    }

    protected override async Task OnInitializedAsync(VisualStudioExtensibility extensibility, CancellationToken cancellationToken)
    {
        await base.OnInitializedAsync(extensibility, cancellationToken).ConfigureAwait(false);
        await GetSaveFormattingListener(extensibility).LogAsync("Loaded").ConfigureAwait(false);
    }

    private SaveFormattingListener GetSaveFormattingListener(VisualStudioExtensibility extensibility)
    {
        lock (sync)
        {
            return saveFormattingListener ??= new SaveFormattingListener(extensibility);
        }
    }
}

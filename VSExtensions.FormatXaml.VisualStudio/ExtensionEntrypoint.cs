namespace VSExtensions.FormatXaml.VisualStudio;

using Microsoft.VisualStudio.Extensibility;

[VisualStudioContribution]
public sealed class ExtensionEntrypoint : Extension
{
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
        }
    };
}

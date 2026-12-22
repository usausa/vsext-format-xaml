namespace BeaverKnife.FormatXaml.VisualStudio;

using BeaverKnife.FormatXaml.VisualStudio.Diagnostics;
using BeaverKnife.FormatXaml.VisualStudio.Documents;
using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Threading;

[VisualStudioContribution]
public sealed class ExtensionEntrypoint : Extension
{
    private readonly Lock sync = new();

    private OutputLog? outputLog;

    private OpenDocuments? openDocuments;

    private DocumentFormatter? documentFormatter;

    private ErrorListReporter? errorListReporter;

    private BulkFormatter? bulkFormatter;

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
            MoreInfo = "https://github.com/usausa/vsext-format-xaml",
            License = "LICENSE.txt",
            Icon = "Icon.png",
            Tags = ["xaml", "formatter", "maui", "avalonia", "wpf"],
            InstallationTargetVersion = "[18.12,)",
            InstallationTargetArchitecture = VisualStudioArchitecture.Amd64 | VisualStudioArchitecture.Arm64,
            Preview = false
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
        serviceCollection.AddSingleton(provider => GetOpenDocuments(provider.GetRequiredService<VisualStudioExtensibility>()));
        serviceCollection.AddSingleton(provider => GetDocumentFormatter(provider.GetRequiredService<VisualStudioExtensibility>()));
        serviceCollection.AddSingleton(provider => GetErrorListReporter(provider.GetRequiredService<VisualStudioExtensibility>()));
        serviceCollection.AddSingleton(provider => GetBulkFormatter(provider.GetRequiredService<VisualStudioExtensibility>()));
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

    private OpenDocuments GetOpenDocuments(VisualStudioExtensibility extensibility)
    {
        lock (sync)
        {
            return openDocuments ??= new OpenDocuments(extensibility);
        }
    }

    private DocumentFormatter GetDocumentFormatter(VisualStudioExtensibility extensibility)
    {
        var documents = GetOpenDocuments(extensibility);
        lock (sync)
        {
            return documentFormatter ??= new DocumentFormatter(extensibility, documents);
        }
    }

    private ErrorListReporter GetErrorListReporter(VisualStudioExtensibility extensibility)
    {
        var log = GetOutputLog(extensibility);
        var joinableTaskFactory = ServiceProvider.GetRequiredService<JoinableTaskFactory>();
        lock (sync)
        {
            return errorListReporter ??= new ErrorListReporter(extensibility, joinableTaskFactory, log);
        }
    }

    private BulkFormatter GetBulkFormatter(VisualStudioExtensibility extensibility)
    {
        var documents = GetOpenDocuments(extensibility);
        var formatter = GetDocumentFormatter(extensibility);
        var log = GetOutputLog(extensibility);
        var reporter = GetErrorListReporter(extensibility);
        lock (sync)
        {
            return bulkFormatter ??= new BulkFormatter(extensibility, documents, formatter, log, reporter);
        }
    }

    private SaveFormattingListener GetSaveFormattingListener(VisualStudioExtensibility extensibility)
    {
        var documents = GetOpenDocuments(extensibility);
        var formatter = GetDocumentFormatter(extensibility);
        var log = GetOutputLog(extensibility);
        var reporter = GetErrorListReporter(extensibility);
        lock (sync)
        {
            return saveFormattingListener ??= new SaveFormattingListener(extensibility, documents, formatter, log, reporter);
        }
    }
}

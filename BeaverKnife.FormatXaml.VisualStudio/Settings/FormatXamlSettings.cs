namespace BeaverKnife.FormatXaml.VisualStudio.Settings;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Settings;

internal static class FormatXamlSettings
{
    public const int DefaultSaveTimeout = 1000;

    private const string CategoryDisplayName = "%BeaverKnife.FormatXaml.VisualStudio.Settings.Category.DisplayName%";

    private const string FormatOnSaveDisplayName = "%BeaverKnife.FormatXaml.VisualStudio.Settings.FormatOnSave.DisplayName%";

    private const string FormatOnSaveDescription = "%BeaverKnife.FormatXaml.VisualStudio.Settings.FormatOnSave.Description%";

    private const string SaveTimeoutDisplayName = "%BeaverKnife.FormatXaml.VisualStudio.Settings.SaveTimeout.DisplayName%";

    private const string SaveTimeoutDescription = "%BeaverKnife.FormatXaml.VisualStudio.Settings.SaveTimeout.Description%";

    [VisualStudioContribution]
    internal static SettingCategory Category { get; } = new("formatXaml", CategoryDisplayName)
    {
        GenerateObserverClass = false
    };

    [VisualStudioContribution]
    internal static Setting.Boolean FormatOnSave { get; } = new("formatOnSave", FormatOnSaveDisplayName, Category, defaultValue: true)
    {
        Description = FormatOnSaveDescription
    };

    [VisualStudioContribution]
    internal static Setting.Integer SaveTimeout { get; } = new("saveTimeout", SaveTimeoutDisplayName, Category, defaultValue: DefaultSaveTimeout)
    {
        Description = SaveTimeoutDescription,
        Minimum = 100,
        Maximum = 10000
    };
}

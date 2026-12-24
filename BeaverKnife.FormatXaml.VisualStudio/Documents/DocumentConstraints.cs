namespace BeaverKnife.FormatXaml.VisualStudio.Documents;

using BeaverKnife.FormatXaml.VisualStudio.Formatting;

using Microsoft.VisualStudio.Extensibility;

internal static class DocumentConstraints
{
    private const string AnyFileNamePattern = ".";

    public static ActivationConstraint ActiveXaml => ActivationConstraint.Or(
        ActivationConstraint.EditorContentType("XAML"),
        ActivationConstraint.EditorContentType("AXAML"),
        ActivationConstraint.And(
            ActivationConstraint.EditorContentType("XML"),
            ActivationConstraint.Not(ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, AnyFileNamePattern))),
        ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveEditorFileName, DocumentFormatter.FileNamePattern),
        ActivationConstraint.ClientContext(ClientContextKey.Shell.ActiveSelectionFileName, DocumentFormatter.FileNamePattern));
}

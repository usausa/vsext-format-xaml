namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

internal static class CommandGroups
{
    private const string XamlUiCommandSet = "4c87b692-1202-46aa-b64c-ef01faec53da";

    private const uint XamlEditorContextMenuId = 0x0103;

    private const ushort TopPriority = 0x0001;

    [VisualStudioContribution]
    internal static CommandGroupConfiguration XamlEditorContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(XamlUiCommandSet), XamlEditorContextMenuId, TopPriority))
    {
        Children = [GroupChild.Command<FormatDocumentCommand>()]
    };
}

namespace BeaverKnife.FormatXaml.VisualStudio.Commands;

using Microsoft.VisualStudio.Extensibility;
using Microsoft.VisualStudio.Extensibility.Commands;

internal static class CommandGroups
{
    private const string XamlUiCommandSet = "4c87b692-1202-46aa-b64c-ef01faec53da";

    private const string ShellMainMenu = "d309f791-903f-11d0-9efc-00a0c911004f";

    private const uint XamlEditorContextMenuId = 0x0103;

    private const uint SolutionContextMenuId = 0x0413;

    private const uint ProjectContextMenuId = 0x0402;

    private const uint FolderContextMenuId = 0x0431;

    private const ushort TopPriority = 0x0001;

    private const ushort SolutionPriority = 0x010F;

    private const ushort ProjectPriority = 0x0107;

    private const ushort FolderPriority = 0x024F;

    [VisualStudioContribution]
    internal static CommandGroupConfiguration XamlEditorContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(XamlUiCommandSet), XamlEditorContextMenuId, TopPriority))
    {
        Children = [GroupChild.Command<FormatDocumentCommand>()]
    };

    [VisualStudioContribution]
    internal static CommandGroupConfiguration SolutionContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(ShellMainMenu), SolutionContextMenuId, SolutionPriority))
    {
        Children = [GroupChild.Command<FormatSolutionCommand>()]
    };

    [VisualStudioContribution]
    internal static CommandGroupConfiguration ProjectContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(ShellMainMenu), ProjectContextMenuId, ProjectPriority))
    {
        Children = [GroupChild.Command<FormatProjectCommand>()]
    };

    [VisualStudioContribution]
    internal static CommandGroupConfiguration FolderContextMenu { get; } = new(GroupPlacement.VsctParent(new Guid(ShellMainMenu), FolderContextMenuId, FolderPriority))
    {
        Children = [GroupChild.Command<FormatFolderCommand>()]
    };
}

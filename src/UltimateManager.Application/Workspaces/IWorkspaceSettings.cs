namespace UltimateManager.Application.Workspaces;

/// <summary>
/// Platform-neutral persistence for the user's active workspace selection.
/// </summary>
public interface IWorkspaceSettings
{
    Guid? GetActiveWorkspaceId();
    void SetActiveWorkspaceId(Guid workspaceId);
}

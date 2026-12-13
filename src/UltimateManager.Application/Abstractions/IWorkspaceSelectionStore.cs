namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Stores the user's locally selected workspace without exposing platform preferences
/// to Application or Infrastructure workflows.
/// </summary>
public interface IWorkspaceSelectionStore
{
    Guid? GetSelectedWorkspaceId();

    void SetSelectedWorkspaceId(Guid workspaceId);
}

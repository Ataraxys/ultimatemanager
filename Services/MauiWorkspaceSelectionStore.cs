using UltimateManager.Application.Abstractions;

namespace UltimateManager.Services;

/// <summary>
/// MAUI adapter for persisting the selected workspace in platform preferences.
/// </summary>
public sealed class MauiWorkspaceSelectionStore : IWorkspaceSelectionStore
{
    private const string WorkspacePreferenceKey = "active-workspace-id";

    public Guid? GetSelectedWorkspaceId()
    {
        var value = Preferences.Default.Get(WorkspacePreferenceKey, string.Empty);
        return Guid.TryParse(value, out var workspaceId) ? workspaceId : null;
    }

    public void SetSelectedWorkspaceId(Guid workspaceId)
    {
        Preferences.Default.Set(WorkspacePreferenceKey, workspaceId.ToString());
    }
}

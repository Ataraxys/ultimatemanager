using UltimateManager.Application.Workspaces;

namespace UltimateManager.Services;

/// <summary>
/// MAUI Preferences adapter for the active workspace setting.
/// </summary>
public sealed class PreferencesWorkspaceSettings : IWorkspaceSettings
{
    private const string WorkspacePreferenceKey = "active-workspace-id";

    public Guid? GetActiveWorkspaceId() =>
        Guid.TryParse(Preferences.Default.Get(WorkspacePreferenceKey, string.Empty), out var id)
            ? id
            : null;

    public void SetActiveWorkspaceId(Guid workspaceId) =>
        Preferences.Default.Set(WorkspacePreferenceKey, workspaceId.ToString());
}

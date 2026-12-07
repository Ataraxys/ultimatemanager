namespace UltimateManager.Application.Workspaces;

/// <summary>Exposes the active tenant/workspace boundary to application use cases.</summary>
public interface IWorkspaceContext
{
    Guid WorkspaceId { get; }
    Task EnsureInitializedAsync(CancellationToken cancellationToken = default);
}

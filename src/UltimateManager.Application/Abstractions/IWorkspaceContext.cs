namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Provides the active workspace boundary to application workflows.
/// Implementations may initialize the local or authenticated workspace context asynchronously.
/// </summary>
public interface IWorkspaceContext
{
    Guid WorkspaceId { get; }

    Task EnsureInitializedAsync(CancellationToken cancellationToken = default);
}

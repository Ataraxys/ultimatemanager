using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Workspace-scoped catalog operations for shared tag definitions.
/// Implementations must resolve the active workspace themselves and validate color indices.
/// </summary>
public interface IWorkspaceTagCatalog
{
    Task<IReadOnlyList<WorkspaceTag>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<WorkspaceTag> SetColorAsync(
        Guid tagId,
        int colorIndex,
        CancellationToken cancellationToken = default);
}

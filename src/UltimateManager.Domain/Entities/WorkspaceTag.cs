namespace UltimateManager.Domain.Entities;

/// <summary>
/// A tag definition shared by contacts in one workspace. Contact membership references
/// this immutable identity; the display name and reusable palette color are metadata.
/// </summary>
public sealed record WorkspaceTag(
    Guid Id,
    Guid WorkspaceId,
    string Name,
    int ColorIndex,
    DateTime CreatedAt,
    DateTime UpdatedAt);

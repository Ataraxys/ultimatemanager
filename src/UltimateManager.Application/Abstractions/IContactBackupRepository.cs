namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Reads a workspace-scoped, lossless contact snapshot for legacy backup serialization.
/// </summary>
public interface IContactBackupRepository
{
    Task<IReadOnlyList<ContactBackupSnapshot>> GetWorkspaceContactsAsync(
        CancellationToken cancellationToken = default);
}

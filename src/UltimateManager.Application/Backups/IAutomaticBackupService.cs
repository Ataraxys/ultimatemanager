namespace UltimateManager.Application.Backups;

/// <summary>
/// Queues a coalesced background backup after a persisted change.
/// Completion means the request was queued, not that the archive has finished.
/// Explicit sharing is handled separately by the backup tools.
/// </summary>
public interface IAutomaticBackupService
{
    Task SaveAfterChangeAsync(CancellationToken cancellationToken = default);
}

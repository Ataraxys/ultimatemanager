namespace UltimateManager.Application.Backups;

/// <summary>
/// Writes a complete archive and publishes it only after every entry has been written.
/// </summary>
public interface IBackupArchiveWriter
{
    Task WriteAsync(
        string archivePath,
        IReadOnlyCollection<BackupArchiveEntry> entries,
        CancellationToken cancellationToken = default);
}

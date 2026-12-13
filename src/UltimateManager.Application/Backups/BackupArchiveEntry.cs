namespace UltimateManager.Application.Backups;

/// <summary>
/// Describes one logical entry in a backup archive without exposing a ZIP implementation.
/// </summary>
public sealed record BackupArchiveEntry(
    string EntryName,
    Func<Stream, CancellationToken, Task> WriteContentAsync);

using UltimateManager.Domain.Clients;

namespace UltimateManager.Application.Backups;

/// <summary>
/// Application port for writing the portable JSON snapshot of contacts.
/// The implementation owns file-system details; callers depend only on this contract.
/// </summary>
public interface IClientBackupSnapshotWriter
{
    string BackupFilePath { get; }

    Task RegenerateAsync(
        IEnumerable<Client> clients,
        CancellationToken cancellationToken = default);
}

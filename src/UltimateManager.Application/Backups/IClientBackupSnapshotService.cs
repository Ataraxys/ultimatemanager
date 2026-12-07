using UltimateManager.Domain.Clients;

namespace UltimateManager.Application.Backups;

/// <summary>
/// Application port for regenerating a local snapshot after contact mutations.
/// Interactive share/import operations are deliberately excluded.
/// </summary>
public interface IClientBackupSnapshotService
{
    Task RegenerateAsync(IEnumerable<Client> clients, CancellationToken cancellationToken = default);
}

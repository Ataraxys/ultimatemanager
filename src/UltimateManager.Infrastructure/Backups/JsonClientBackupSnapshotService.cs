using UltimateManager.Application.Backups;
using UltimateManager.Domain.Clients;

namespace UltimateManager.Infrastructure.Backups;

/// <summary>
/// Adapts the application snapshot port to the infrastructure JSON writer.
/// It contains no MAUI picker, sharing, or UI concerns.
/// </summary>
public sealed class JsonClientBackupSnapshotService(IClientBackupSnapshotWriter writer)
    : IClientBackupSnapshotService
{
    private readonly IClientBackupSnapshotWriter _writer = writer
        ?? throw new ArgumentNullException(nameof(writer));

    public Task RegenerateAsync(
        IEnumerable<Client> clients,
        CancellationToken cancellationToken = default) =>
        _writer.RegenerateAsync(clients, cancellationToken);
}

using UltimateManager.Models;
using UltimateManager.Application.Backups;
using UltimateManager.Services;

internal sealed class ClientBackupStub : IClientBackupService, IClientBackupSnapshotService, IAutomaticBackupService
{
    public string BackupFilePath => Path.Combine(Path.GetTempPath(), "unused-client-backup.json");

    public int RegenerationCount { get; private set; }

    public int SaveRequestCount { get; private set; }

    public IReadOnlyList<Client> LastClients { get; private set; } = [];

    public Exception? RegenerationException { get; set; }

    public Task RegenerateAsync(IEnumerable<Client> clients, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (RegenerationException is not null)
        {
            throw RegenerationException;
        }

        RegenerationCount++;
        LastClients = clients.ToList();
        return Task.CompletedTask;
    }

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SaveRequestCount++;
        return Task.CompletedTask;
    }

    public Task ShareAsync(CancellationToken cancellationToken = default)
    {
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<Client>> PickAndReadAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult<IReadOnlyList<Client>>([]);
    }
}

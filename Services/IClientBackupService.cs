using UltimateManager.Models;

namespace UltimateManager.Services;

public interface IClientBackupService
{
    string BackupFilePath { get; }

    Task ShareAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Client>> PickAndReadAsync(CancellationToken cancellationToken = default);
}

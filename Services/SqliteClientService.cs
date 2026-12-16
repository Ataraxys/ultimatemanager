using UltimateManager.Application.UseCases;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// MAUI compatibility adapter. It maps the presentation Client model to the
/// Application contact model and coordinates host-level backup side effects.
/// </summary>
public sealed class SqliteClientService : IClientService
{
    private readonly ContactDirectory _directory;
    private readonly IClientBackupOrchestrator _backupOrchestrator;

    public SqliteClientService(
        ContactDirectory directory,
        IClientBackupOrchestrator backupOrchestrator)
    {
        _directory = directory ?? throw new ArgumentNullException(nameof(directory));
        _backupOrchestrator = backupOrchestrator ?? throw new ArgumentNullException(nameof(backupOrchestrator));
    }

    public async Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await _directory.GetAllAsync(cancellationToken)).Select(SqliteClientRepository.Map).ToList();

    public async Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        (await _directory.GetByIdAsync(id, cancellationToken)) is { } contact
            ? SqliteClientRepository.Map(contact)
            : null;

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        var created = SqliteClientRepository.Map(await _directory.CreateAsync(
            SqliteClientRepository.Map(client), cancellationToken));
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
        return created;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        var updated = SqliteClientRepository.Map(await _directory.UpdateAsync(
            SqliteClientRepository.Map(client), cancellationToken));
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
        return updated;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _directory.DeleteAsync(id, cancellationToken);
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default) =>
        (await _directory.SearchAsync(searchText, cancellationToken)).Select(SqliteClientRepository.Map).ToList();
}

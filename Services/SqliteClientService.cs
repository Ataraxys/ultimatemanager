using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Models;

namespace UltimateManager.Services;

public sealed class SqliteClientService : IClientService
{
    private readonly SqliteContactSchemaInitializer _initializer;
    private readonly SqliteClientRepository _repository;
    private readonly SqliteClientDeletionService _deletionService;
    private readonly IClientBackupOrchestrator _backupOrchestrator;

    public SqliteClientService(
        SqliteContactSchemaInitializer initializer,
        IContactRepository contactRepository,
        IContactDeletionRepository contactDeletionRepository,
        IClientBackupOrchestrator backupOrchestrator)
    {
        _initializer = initializer ?? throw new ArgumentNullException(nameof(initializer));
        _repository = new SqliteClientRepository(contactRepository);
        _deletionService = new SqliteClientDeletionService(contactDeletionRepository);
        _backupOrchestrator = backupOrchestrator ?? throw new ArgumentNullException(nameof(backupOrchestrator));
    }

    public async Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _repository.GetAllAsync(cancellationToken);
    }

    public async Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _repository.GetByIdAsync(id, cancellationToken);
    }

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var created = await _repository.CreateAsync(client, cancellationToken);
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
        return created;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var updated = await _repository.UpdateAsync(client, cancellationToken);
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
        return updated;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _deletionService.DeleteAsync(id, cancellationToken);
        await _backupOrchestrator.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _repository.SearchAsync(searchText, cancellationToken);
    }

    private Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _initializer.EnsureInitializedAsync(cancellationToken);
}

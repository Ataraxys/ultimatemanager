using UltimateManager.Models;

namespace UltimateManager.Services;

public sealed class SqliteClientService : IClientService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteClientPersistenceInitializer _initializer;
    private readonly SqliteClientRepository _repository;
    private readonly SqliteClientDeletionService _deletionService;
    private readonly IClientBackupService _backupService;

    public SqliteClientService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IClientBackupService backupService)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _backupService = backupService;
        _initializer = new SqliteClientPersistenceInitializer(database, workspaceContext);
        _repository = new SqliteClientRepository(database, workspaceContext);
        _deletionService = new SqliteClientDeletionService(database, workspaceContext);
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
        await RegenerateBackupAsync(cancellationToken);
        return created;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var updated = await _repository.UpdateAsync(client, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
        return updated;
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _deletionService.DeleteAsync(id, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _repository.SearchAsync(searchText, cancellationToken);
    }

    private Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _initializer.EnsureInitializedAsync(cancellationToken);

    private async Task RegenerateBackupAsync(CancellationToken cancellationToken)
    {
        var clients = await _database.ReadAsync(
            connection => connection.Table<Client>()
                .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
                .ToListAsync(),
            cancellationToken);
        await _backupService.RegenerateAsync(clients, cancellationToken);
    }
}

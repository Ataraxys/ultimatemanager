using UltimateManager.Models;

namespace UltimateManager.Services;

public sealed class SqliteClientService : IClientService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteClientPersistenceInitializer _initializer;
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
        _deletionService = new SqliteClientDeletionService(database, workspaceContext);
    }

    public async Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(connection => connection.Table<Client>()
            .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(client => client.Identity)
            .ThenBy(client => client.LastName)
            .ThenBy(client => client.FirstName)
            .ToListAsync(), cancellationToken);
    }

    public async Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var client = await connection.FindAsync<Client>(id);
            return client?.WorkspaceId == _workspaceContext.WorkspaceId ? client : null;
        }, cancellationToken);
    }

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(client), cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
        return client;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Find<Client>(client.Id);
            if (existing is null || existing.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le client n’existe pas dans l’espace de travail actif.");
            }

            client.WorkspaceId = existing.WorkspaceId;
            client.CreatedAt = existing.CreatedAt;
            connection.Update(client);
        }, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
        return client;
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
        var pattern = $"%{searchText.Trim()}%";

        return await _database.ReadAsync(connection => connection.QueryAsync<Client>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? AND (Identity LIKE ? OR FirstName LIKE ? OR LastName LIKE ? OR TagsJson LIKE ? OR City LIKE ? OR PhoneNumber LIKE ?) ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern), cancellationToken);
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

using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Owns the SQLite queries and writes for the Clients aggregate.
/// Workspace scoping is enforced at the persistence boundary.
/// </summary>
internal sealed class SqliteClientRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteClientRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
    }

    public Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default) =>
        _database.ReadAsync(async connection => (IReadOnlyList<Client>)await connection.Table<Client>()
            .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(client => client.Identity)
            .ThenBy(client => client.LastName)
            .ThenBy(client => client.FirstName)
            .ToListAsync(), cancellationToken);

    public Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        _database.ReadAsync(async connection =>
        {
            var client = await connection.FindAsync<Client>(id);
            return client?.WorkspaceId == _workspaceContext.WorkspaceId ? client : null;
        }, cancellationToken);

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(client), cancellationToken);
        return client;
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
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
        return client;
    }

    public Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        var pattern = $"%{searchText.Trim()}%";
        return _database.ReadAsync(async connection => (IReadOnlyList<Client>)await connection.QueryAsync<Client>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? AND (Identity LIKE ? OR FirstName LIKE ? OR LastName LIKE ? OR TagsJson LIKE ? OR City LIKE ? OR PhoneNumber LIKE ?) ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern,
            pattern), cancellationToken);
    }
}

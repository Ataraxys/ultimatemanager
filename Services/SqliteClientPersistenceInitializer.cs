using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Owns the SQLite schema initialization and legacy Clients-table upgrades.
/// Keeps persistence bootstrap separate from contact CRUD operations.
/// </summary>
internal sealed class SqliteClientPersistenceInitializer
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteClientPersistenceInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _initializationTask = new Lazy<Task>(InitializeTablesAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private async Task InitializeTablesAsync()
    {
        await _database.InitializeAsync();
        var clientsTableExists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1);
        if (clientsTableExists)
        {
            var columns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
            if (columns.All(column => column.Name != nameof(Client.WorkspaceId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(Client.Identity)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN Identity TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(Client.TagsJson)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN TagsJson TEXT NOT NULL DEFAULT '[]'"));
            }

            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "UPDATE Clients SET Identity = TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) WHERE Identity IS NULL OR Identity = ''"));
        }

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<Client>());
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty));
    }
}

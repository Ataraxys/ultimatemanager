using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Creates and upgrades the legacy Clients table using the Infrastructure row model.
/// Existing table and column names are deliberately preserved for backward compatibility.
/// </summary>
public sealed class SqliteContactSchemaInitializer
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteContactSchemaInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _initializationTask = new Lazy<Task>(InitializeSchemaAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private async Task InitializeSchemaAsync()
    {
        await _database.InitializeAsync();
        var clientsTableExists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1);

        if (clientsTableExists)
        {
            var columns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
            if (columns.All(column => column.Name != nameof(ContactRow.WorkspaceId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(ContactRow.Identity)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN Identity TEXT NOT NULL DEFAULT ''"));
            }

            if (columns.All(column => column.Name != nameof(ContactRow.TagsJson)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN TagsJson TEXT NOT NULL DEFAULT '[]'"));
            }

            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "UPDATE Clients SET Identity = TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) WHERE Identity IS NULL OR Identity = ''"));
        }

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<ContactRow>());
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty));
    }
}

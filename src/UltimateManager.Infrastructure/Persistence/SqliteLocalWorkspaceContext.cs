using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Migrations;
using UltimateManager.Infrastructure.Persistence.Models;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Selects the active workspace using the legacy-compatible schema, then applies
/// the single ordered database migration catalog.
/// </summary>
public sealed class SqliteLocalWorkspaceContext : IWorkspaceContext
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceSelectionStore _selectionStore;
    private readonly Task _initializationTask;
    private Guid _workspaceId;

    public SqliteLocalWorkspaceContext(
        ISqliteDatabase database,
        IWorkspaceSelectionStore selectionStore)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _selectionStore = selectionStore ?? throw new ArgumentNullException(nameof(selectionStore));
        _workspaceId = _selectionStore.GetSelectedWorkspaceId() ?? Guid.Empty;
        _initializationTask = InitializeAsync();
    }

    public Guid WorkspaceId => _workspaceId;

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _initializationTask.WaitAsync(cancellationToken);
    }

    private async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<WorkspaceSelectionRow>());

        var workspace = await _database.ExecuteWriteAsync(async connection =>
        {
            var active = _workspaceId == Guid.Empty
                ? null
                : await connection.FindAsync<WorkspaceSelectionRow>(_workspaceId);

            if (active is not null)
                return active;

            var existing = await connection.Table<WorkspaceSelectionRow>()
                .OrderBy(item => item.CreatedAt)
                .FirstOrDefaultAsync();

            if (existing is not null)
                return existing;

            var created = new WorkspaceSelectionRow
            {
                Id = Guid.NewGuid(),
                Name = "Espace personnel",
                CreatedAt = DateTime.UtcNow
            };

            await connection.InsertAsync(created);
            return created;
        });

        _workspaceId = workspace.Id;
        _selectionStore.SetSelectedWorkspaceId(_workspaceId);

        var migrationRunner = new SqliteMigrationRunner(
            _database,
            SqliteMigrationCatalog.Create(this));
        await migrationRunner.EnsureAppliedAsync();
    }
}

using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence.Entities;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Resolves and initializes the local workspace using infrastructure persistence
/// and a host-provided settings adapter.
/// </summary>
public sealed class LocalWorkspaceContext : IWorkspaceContext
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceSettings _settings;
    private readonly Task _initializationTask;
    private Guid _workspaceId;

    public LocalWorkspaceContext(ISqliteDatabase database, IWorkspaceSettings settings)
    {
        _database = database;
        _settings = settings;
        _workspaceId = settings.GetActiveWorkspaceId() ?? Guid.Empty;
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
        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<Workspace>());
        var workspaceColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Workspaces"));
        if (workspaceColumns.All(column => column.Name != nameof(Workspace.DefaultTemplateId)))
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE Workspaces ADD COLUMN DefaultTemplateId TEXT NOT NULL DEFAULT ''"));
        }

        var workspace = await _database.ExecuteWriteAsync(async connection =>
        {
            var active = _workspaceId == Guid.Empty
                ? null
                : await connection.FindAsync<Workspace>(_workspaceId);
            if (active is not null)
            {
                return active;
            }

            var existing = await connection.Table<Workspace>()
                .OrderBy(item => item.CreatedAt)
                .FirstOrDefaultAsync();
            if (existing is not null)
            {
                return existing;
            }

            var created = new Workspace
            {
                Id = Guid.NewGuid(),
                Name = "Espace personnel",
                CreatedAt = DateTime.UtcNow
            };
            await connection.InsertAsync(created);
            return created;
        });

        _workspaceId = workspace.Id;
        _settings.SetActiveWorkspaceId(_workspaceId);
    }
}

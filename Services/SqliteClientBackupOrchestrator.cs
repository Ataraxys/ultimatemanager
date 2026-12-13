using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Coordinates regeneration of the active workspace's client backup after mutations.
/// </summary>
internal sealed class SqliteClientBackupOrchestrator
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IClientBackupService _backupService;

    public SqliteClientBackupOrchestrator(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IClientBackupService backupService)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _backupService = backupService;
    }

    public async Task RegenerateAsync(CancellationToken cancellationToken = default)
    {
        var clients = await _database.ReadAsync(
            connection => connection.Table<Client>()
                .Where(client => client.WorkspaceId == _workspaceContext.WorkspaceId)
                .ToListAsync(),
            cancellationToken);

        await _backupService.RegenerateAsync(clients, cancellationToken);
    }
}

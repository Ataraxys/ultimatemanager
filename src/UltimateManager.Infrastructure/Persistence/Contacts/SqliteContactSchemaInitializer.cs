using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Migrations;
using UltimateManager.Infrastructure.Persistence.Contacts.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Ensures the versioned contact schema is applied while preserving the legacy Clients table.
/// </summary>
public sealed class SqliteContactSchemaInitializer
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteContactSchemaInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        ArgumentNullException.ThrowIfNull(database);
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _migrationRunner = new SqliteMigrationRunner(
            database,
            [new InitialContactSchemaMigration(_workspaceContext.WorkspaceId)]);
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _migrationRunner.EnsureAppliedAsync(cancellationToken);
    }
}

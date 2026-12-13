using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility initializer for the generic dynamic-form engine.
/// Schema ownership is centralized in Infrastructure's migration catalog.
/// </summary>
internal sealed class SqliteDynamicFormInitializer
{
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteDynamicFormInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(workspaceContext);
        _migrationRunner = new SqliteMigrationRunner(
            database,
            SqliteMigrationCatalog.Create(workspaceContext));
    }

    internal Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _migrationRunner.EnsureAppliedAsync(cancellationToken);
}

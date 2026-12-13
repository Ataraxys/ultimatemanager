using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility initializer for the generic dynamic-form engine.
/// Schema ownership is centralized in Infrastructure's migration catalog.
/// </summary>
internal sealed class SqliteDynamicFormInitializer
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteDynamicFormInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        ArgumentNullException.ThrowIfNull(database);
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _migrationRunner = new SqliteMigrationRunner(
            database,
            SqliteMigrationCatalog.Create(workspaceContext));
    }

    internal async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _migrationRunner.EnsureAppliedAsync(cancellationToken);
    }
}

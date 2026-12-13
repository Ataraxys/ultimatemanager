using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI compatibility wrapper. Contact schema ownership lives in Infrastructure.
/// </summary>
internal sealed class SqliteClientPersistenceInitializer
{
    private readonly SqliteContactSchemaInitializer _initializer;

    public SqliteClientPersistenceInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _initializer = new SqliteContactSchemaInitializer(database, workspaceContext);
    }

    internal Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _initializer.EnsureInitializedAsync(cancellationToken);
}

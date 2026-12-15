using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility facade for generic Dynamic Forms initialization.
/// The shared Application port owns the global schema initialization contract.
/// </summary>
internal sealed class SqliteDynamicFormInitializer
{
    private readonly IContactSchemaInitializer _schemaInitializer;

    public SqliteDynamicFormInitializer(IContactSchemaInitializer schemaInitializer)
    {
        _schemaInitializer = schemaInitializer ?? throw new ArgumentNullException(nameof(schemaInitializer));
    }

    // Compatibility constructor for legacy callers; production DI shares one schema initializer.
    public SqliteDynamicFormInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
        : this(new SqliteContactSchemaInitializer(database, workspaceContext))
    {
    }

    internal Task InitializeAsync(CancellationToken cancellationToken = default) =>
        _schemaInitializer.EnsureInitializedAsync(cancellationToken);
}

using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms;

/// <summary>
/// Owns additive, backward-compatible SQLite schema initialization for DynamicForms.
/// Both read and write adapters share this initializer instead of depending on one another.
/// </summary>
public sealed class SqliteDynamicFormSchemaInitializer
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Lazy<Task> _initializationTask;

    public SqliteDynamicFormSchemaInitializer(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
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

        // Capture the legacy schema before CreateTableAsync: sqlite-net may add
        // missing mapped columns while opening an existing table, which would
        // otherwise hide the fact that IsReusable needs a data backfill.
        var templateColumnsBeforeInitialization = await _database.ReadAsync(
            connection => connection.GetTableInfoAsync("EntityTemplates"));
        var templateTableExisted = templateColumnsBeforeInitialization.Count > 0;
        var reusableColumnWasMissing = templateTableExisted &&
            templateColumnsBeforeInitialization.All(column => column.Name != nameof(DynamicTemplateRow.IsReusable));

        await _database.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<DynamicTemplateRow>();
            await connection.CreateTableAsync<DynamicBlockRow>();
            await connection.CreateTableAsync<DynamicFieldRow>();
            await connection.CreateTableAsync<DynamicRecordRow>();
            await connection.CreateTableAsync<DynamicBlockInstanceRow>();
            await connection.CreateTableAsync<DynamicFieldValueRow>();
            await connection.CreateTableAsync<DynamicBlockTemplateRow>();
            await connection.CreateTableAsync<DynamicBlockTemplateFieldRow>();
        });

        var recordColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityRecords"));
        if (recordColumns.All(column => column.Name != nameof(DynamicRecordRow.ExternalEntityId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityRecords ADD COLUMN ExternalEntityId TEXT NOT NULL DEFAULT ''"));

        var fieldColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("FieldDefinitions"));
        if (fieldColumns.All(column => column.Name != nameof(DynamicFieldRow.LogicalId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE FieldDefinitions ADD COLUMN LogicalId TEXT NOT NULL DEFAULT ''"));
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE FieldDefinitions SET LogicalId = Id WHERE LogicalId IS NULL OR LogicalId = ''"));

        var templateColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityTemplates"));
        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.OwnerClientId)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN OwnerClientId TEXT NULL"));

        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.IsReusable)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsReusable INTEGER NOT NULL DEFAULT 1"));

        if (templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.IsSystem)))
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsSystem INTEGER NOT NULL DEFAULT 0"));

        // Preserve the semantic migration formerly performed by the legacy DynamicForms
        // service. The active Application adapters now use this initializer directly.
        // Keep the conversion transactional so a failure cannot leave only part of the
        // ownership backfill applied.
        await _database.ExecuteTransactionAsync(connection =>
        {
            if (reusableColumnWasMissing)
            {
                // The old schema had no IsReusable value to preserve. Restore the
                // historical default for shared templates, then mark the legacy
                // generic client template private. Per-client ownership is applied
                // below from EntityRecords.
                connection.Execute(
                    "UPDATE EntityTemplates SET IsReusable = CASE " +
                    "WHEN OwnerClientId IS NOT NULL OR Name = ? THEN 0 ELSE 1 END",
                    "Fiche client");
            }

            // Filter in memory after materialization: sqlite-net's expression translator
            // cannot reliably compile Guid comparisons on legacy TEXT columns.
            var records = connection.Table<DynamicRecordRow>()
                .ToList()
                .Where(record => record.ExternalEntityId != Guid.Empty)
                .ToList();

            foreach (var record in records)
            {
                connection.Execute(
                    "UPDATE EntityTemplates SET OwnerClientId = ?, IsReusable = 0 " +
                    "WHERE Id = ? AND WorkspaceId = ? AND OwnerClientId IS NULL AND Name = ?",
                    record.ExternalEntityId.ToString("D"),
                    record.TemplateId.ToString("D"),
                    record.WorkspaceId.ToString("D"),
                    $"Fiche de {record.ExternalEntityId:N}");
            }
        });
    }
}

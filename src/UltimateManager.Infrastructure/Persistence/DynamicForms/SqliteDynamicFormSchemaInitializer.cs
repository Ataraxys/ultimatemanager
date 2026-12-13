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

        var reusableColumnAdded = templateColumns.All(column => column.Name != nameof(DynamicTemplateRow.IsReusable));
        if (reusableColumnAdded)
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
            if (reusableColumnAdded)
            {
                foreach (var template in connection.Table<DynamicTemplateRow>().ToList())
                {
                    if (template.OwnerClientId is not null ||
                        string.Equals(template.Name, "Fiche client", StringComparison.Ordinal))
                    {
                        template.IsReusable = false;
                        connection.Update(template);
                    }
                }
            }

            var records = connection.Table<DynamicRecordRow>()
                .Where(record => record.ExternalEntityId != Guid.Empty)
                .ToList();

            foreach (var record in records)
            {
                var template = connection.Find<DynamicTemplateRow>(record.TemplateId);
                if (template is null ||
                    template.WorkspaceId != record.WorkspaceId ||
                    template.OwnerClientId is not null ||
                    !string.Equals(template.Name, $"Fiche de {record.ExternalEntityId:N}", StringComparison.Ordinal))
                {
                    continue;
                }

                template.OwnerClientId = record.ExternalEntityId;
                template.IsReusable = false;
                connection.Update(template);
            }
        });
    }
}

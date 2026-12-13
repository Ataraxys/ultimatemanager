using SQLite;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns generic dynamic-form SQLite schema initialization and migrations.
/// It uses the shared database coordinator and never creates a private SQLite connection.
/// </summary>
internal sealed class SqliteDynamicFormInitializer
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteDynamicFormInitializer(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
    }



    internal async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        var recordsTableExists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'EntityRecords'") == 1);
        if (recordsTableExists)
        {
            var existingRecordColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityRecords"));
            if (existingRecordColumns.All(column => column.Name != nameof(EntityRecord.ExternalEntityId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE EntityRecords ADD COLUMN ExternalEntityId TEXT NOT NULL DEFAULT ''"));
            }
        }

        await _database.ExecuteWriteAsync(async connection =>
        {
            await connection.CreateTableAsync<EntityTemplate>();
            await connection.CreateTableAsync<BlockDefinition>();
            await connection.CreateTableAsync<FieldDefinition>();
            await connection.CreateTableAsync<EntityRecord>();
            await connection.CreateTableAsync<BlockInstance>();
            await connection.CreateTableAsync<FieldValue>();
            await connection.CreateTableAsync<BlockTemplate>();
            await connection.CreateTableAsync<BlockTemplateField>();
        });

        var templateColumns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("EntityTemplates"));
        if (templateColumns.All(column => column.Name != nameof(EntityTemplate.OwnerClientId)))
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN OwnerClientId TEXT NULL"));
        }

        var reusableColumnAdded = templateColumns.All(column => column.Name != nameof(EntityTemplate.IsReusable));
        var systemColumnAdded = templateColumns.All(column => column.Name != nameof(EntityTemplate.IsSystem));
        if (reusableColumnAdded)
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsReusable INTEGER NOT NULL DEFAULT 1"));
        }

        if (systemColumnAdded)
        {
            await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                "ALTER TABLE EntityTemplates ADD COLUMN IsSystem INTEGER NOT NULL DEFAULT 0"));
        }

    }






}

using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Makes a field belong to a template independently from an optional block.
/// Existing fields are backfilled from their current parent block without changing IDs or values.
/// </summary>
internal sealed class StandaloneFieldsMigration : ISqliteMigration
{
    public int Version => 7;
    public string Name => "Support standalone dynamic fields";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        if (connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'FieldDefinitions'") == 0)
            return;

        var columns = connection.GetTableInfo("FieldDefinitions");
        if (columns.Any(column => column.Name == "TemplateId") &&
            columns.First(column => column.Name == "BlockDefinitionId").Type.EndsWith("NULL", StringComparison.OrdinalIgnoreCase))
            return;

        var orphanedFields = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldDefinitions f " +
            "LEFT JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId " +
            "WHERE b.Id IS NULL");
        if (orphanedFields != 0)
            throw new InvalidOperationException(
                "La migration des champs autonomes est interrompue : certains champs historiques ne sont rattachés à aucun bloc.");

        connection.Execute("DROP TABLE IF EXISTS FieldDefinitions_StandaloneMigration");
        connection.Execute(
            "CREATE TABLE FieldDefinitions_StandaloneMigration (" +
            "Id TEXT NOT NULL PRIMARY KEY, " +
            "BlockDefinitionId TEXT NULL, " +
            "TemplateId TEXT NOT NULL, " +
            "Label TEXT NOT NULL, " +
            "FieldType INTEGER NOT NULL, " +
            "DisplayOrder INTEGER NOT NULL, " +
            "OptionsJson TEXT NOT NULL)");

        connection.Execute(
            "INSERT INTO FieldDefinitions_StandaloneMigration " +
            "(Id, BlockDefinitionId, TemplateId, Label, FieldType, DisplayOrder, OptionsJson) " +
            "SELECT f.Id, f.BlockDefinitionId, b.TemplateId, f.Label, f.FieldType, f.DisplayOrder, f.OptionsJson " +
            "FROM FieldDefinitions f INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId");

        var oldCount = connection.ExecuteScalar<int>("SELECT COUNT(*) FROM FieldDefinitions");
        var migratedCount = connection.ExecuteScalar<int>("SELECT COUNT(*) FROM FieldDefinitions_StandaloneMigration");
        if (oldCount != migratedCount)
            throw new InvalidOperationException(
                "La migration des champs autonomes n'a pas pu préserver toutes les définitions historiques.");

        connection.Execute("DROP TABLE FieldDefinitions");
        connection.Execute("ALTER TABLE FieldDefinitions_StandaloneMigration RENAME TO FieldDefinitions");
        connection.Execute("CREATE INDEX IF NOT EXISTS IX_FieldDefinitions_BlockDefinitionId ON FieldDefinitions (BlockDefinitionId)");
        connection.Execute("CREATE INDEX IF NOT EXISTS IX_FieldDefinitions_TemplateId ON FieldDefinitions (TemplateId)");
    }
}

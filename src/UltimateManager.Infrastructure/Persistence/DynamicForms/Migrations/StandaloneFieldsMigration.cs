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
        var hasTemplateId = columns.Any(column => column.Name == "TemplateId");
        if (hasTemplateId)
        {
            var mismatchedFieldOwners = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM FieldDefinitions f " +
                "INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId " +
                "WHERE f.TemplateId IS NOT NULL AND f.TemplateId <> '' AND f.TemplateId <> b.TemplateId");
            if (mismatchedFieldOwners != 0)
            {
                throw new InvalidOperationException(
                    "La migration des champs autonomes est interrompue : certains champs déclarent un modèle différent de celui de leur bloc parent.");
            }
        }

        if (hasTemplateId)
        {
            var mismatchedFieldOwners = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM FieldDefinitions f " +
                "INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId " +
                "WHERE f.TemplateId IS NOT NULL AND f.TemplateId <> '' AND f.TemplateId <> b.TemplateId");
            if (mismatchedFieldOwners != 0)
            {
                throw new InvalidOperationException(
                    "La migration des champs autonomes est interrompue : certains champs déclarent un modèle différent de celui de leur bloc parent.");
            }
        }

        var blockColumn = columns.FirstOrDefault(column => column.Name == "BlockDefinitionId");
        var blockColumnIsNotNull = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM pragma_table_info('FieldDefinitions') " +
            "WHERE name = 'BlockDefinitionId' AND \"notnull\" = 1") > 0;

        if (hasTemplateId && !blockColumnIsNotNull)
        {
            connection.Execute(
                "UPDATE FieldDefinitions SET TemplateId = (" +
                "SELECT TemplateId FROM BlockDefinitions WHERE Id = FieldDefinitions.BlockDefinitionId) " +
                "WHERE (TemplateId IS NULL OR TemplateId = '') AND BlockDefinitionId IS NOT NULL");
            return;
        }

        var orphanedFields = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM FieldDefinitions f " +
            "LEFT JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId " +
            "WHERE (f.BlockDefinitionId IS NOT NULL AND b.Id IS NULL) " +
            (hasTemplateId ? "OR (f.BlockDefinitionId IS NULL AND (f.TemplateId IS NULL OR f.TemplateId = ''))" : ""));
        if (orphanedFields != 0)
            throw new InvalidOperationException(
                "La migration des champs autonomes est interrompue : certains champs historiques ne sont rattachés à aucun modèle.");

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
            "SELECT f.Id, f.BlockDefinitionId, " +
            (hasTemplateId ? "COALESCE(NULLIF(f.TemplateId, ''), b.TemplateId)" : "b.TemplateId") +
            ", f.Label, f.FieldType, f.DisplayOrder, f.OptionsJson " +
            "FROM FieldDefinitions f LEFT JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId");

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

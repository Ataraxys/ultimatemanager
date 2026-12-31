using SQLite;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Adds stable source-field provenance to cloned dynamic-form definitions.
/// Existing rows remain explicitly unmapped; no label-based backfill is permitted.
/// </summary>
internal sealed class SourceFieldIdentityMigration : ISqliteMigration
{
    public int Version => 12;
    public string Name => "Persist source field identity for private template clones";

    public void Apply(SQLiteConnection connection)
    {
        if (connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'FieldDefinitions'") == 0)
            return;

        if (connection.GetTableInfo("FieldDefinitions")
            .All(column => column.Name != "SourceFieldDefinitionId"))
        {
            connection.Execute(
                "ALTER TABLE FieldDefinitions ADD COLUMN SourceFieldDefinitionId TEXT NULL");
        }
    }
}

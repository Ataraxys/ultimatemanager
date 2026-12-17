using SQLite;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Creates the dynamic-form schema and adopts legacy columns without deleting old data.
/// </summary>
internal sealed class DynamicFormsSchemaMigration : ISqliteMigration
{
    public int Version => 2;
    public string Name => "Dynamic forms schema and generic ownership";

    public void Apply(SQLiteConnection connection)
    {
        EnsureColumn(connection, "EntityRecords", nameof(EntityRecordRow.ExternalEntityId),
            "TEXT NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'");

        EnsureColumn(connection, "EntityTemplates", nameof(EntityTemplateRow.OwnerEntityId), "TEXT NULL");
        EnsureColumn(connection, "EntityTemplates", nameof(EntityTemplateRow.OwnerEntityType),
            "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "EntityTemplates", nameof(EntityTemplateRow.IsReusable),
            "INTEGER NOT NULL DEFAULT 1");
        EnsureColumn(connection, "EntityTemplates", nameof(EntityTemplateRow.IsSystem),
            "INTEGER NOT NULL DEFAULT 0");

        connection.CreateTable<EntityTemplateRow>();
        connection.CreateTable<BlockDefinitionRow>();
        connection.CreateTable<FieldDefinitionRow>();
        connection.CreateTable<EntityRecordRow>();
        connection.CreateTable<BlockInstanceRow>();
        connection.CreateTable<FieldValueRow>();
        connection.CreateTable<BlockTemplateRow>();
        connection.CreateTable<BlockTemplateFieldRow>();

        var templateColumns = connection.GetTableInfo("EntityTemplates");
        if (templateColumns.Any(column => column.Name == "OwnerClientId"))
        {
            connection.Execute(
                "UPDATE EntityTemplates SET OwnerEntityId = OwnerClientId, OwnerEntityType = 'Client', IsReusable = 0 " +
                "WHERE OwnerClientId IS NOT NULL AND (OwnerEntityId IS NULL OR OwnerEntityId = '')");
        }

        connection.Execute(
            "UPDATE EntityTemplates SET IsReusable = 0 " +
            "WHERE OwnerEntityId IS NOT NULL OR Name = 'Fiche client'");
    }

    private static void EnsureColumn(SQLiteConnection connection, string tableName, string columnName, string definition)
    {
        if (connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = ?", tableName) == 0)
            return;

        if (connection.GetTableInfo(tableName).All(column => column.Name != columnName))
            connection.Execute($"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {definition}");
    }
}

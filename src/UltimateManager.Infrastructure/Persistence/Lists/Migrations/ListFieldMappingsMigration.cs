using SQLite;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Lists.Migrations;

/// <summary>Adds explicit source-field mapping documents to list definitions and templates.</summary>
internal sealed class ListFieldMappingsMigration : ISqliteMigration
{
    public int Version => 11;
    public string Name => "Add generic list field source mappings";

    public void Apply(SQLiteConnection connection)
    {
        EnsureColumn(connection, "ListDefinitions", "FieldMappingsJson", "TEXT NOT NULL DEFAULT '[]'");
        EnsureColumn(connection, "ListTemplates", "FieldMappingsJson", "TEXT NOT NULL DEFAULT '[]'");
    }

    private static void EnsureColumn(SQLiteConnection connection, string tableName, string columnName, string definition)
    {
        if (connection.GetTableInfo(tableName).All(column => column.Name != columnName))
            connection.Execute($"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {definition}");
    }
}

using System.Text.Json;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Adds an explicit page-composition layer to existing templates.
/// Historical blocks are assigned to a single default page without changing their IDs or values.
/// </summary>
internal sealed class DynamicFormPagesMigration : ISqliteMigration
{
    public int Version => 6;
    public string Name => "Add dynamic-form page layout";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        EnsureColumn(connection, "EntityTemplates", nameof(EntityTemplateRow.PageLayoutJson),
            "TEXT NOT NULL DEFAULT '[]'");

        foreach (var template in connection.Table<EntityTemplateRow>().ToList())
        {
            if (!string.IsNullOrWhiteSpace(template.PageLayoutJson) &&
                !string.Equals(template.PageLayoutJson, "[]", StringComparison.Ordinal))
                continue;

            var blocks = connection.Table<BlockDefinitionRow>()
                .Where(block => block.TemplateId == template.Id)
                .OrderBy(block => block.DisplayOrder)
                .ToList();

            var page = new PageLayoutPage(
                Guid.NewGuid(),
                "Général",
                0,
                blocks.Select((block, index) => new PageLayoutItem(
                    "Block", block.Id, null, index)).ToList());

            template.PageLayoutJson = JsonSerializer.Serialize(new PageLayoutDocument([page]));
            connection.Update(template);
        }
    }

    private static void EnsureColumn(
        SQLite.SQLiteConnection connection,
        string tableName,
        string columnName,
        string definition)
    {
        if (connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = ?", tableName) == 0)
            return;

        if (connection.GetTableInfo(tableName).All(column => column.Name != columnName))
            connection.Execute($"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {definition}");
    }

    private sealed record PageLayoutDocument(IReadOnlyList<PageLayoutPage> Pages);
    private sealed record PageLayoutPage(Guid Id, string Title, int DisplayOrder, IReadOnlyList<PageLayoutItem> Items);
    private sealed record PageLayoutItem(string Type, Guid? BlockId, Guid? FieldId, int DisplayOrder);
}

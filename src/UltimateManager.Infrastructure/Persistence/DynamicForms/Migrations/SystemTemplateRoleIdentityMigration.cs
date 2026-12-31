using SQLite;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Adds semantic role keys to the built-in Contact template. Legacy labels are used
/// only once, during this compatibility migration, and only when a role candidate is unique.
/// Runtime template maintenance resolves definitions exclusively by persisted role key.
/// </summary>
internal sealed class SystemTemplateRoleIdentityMigration : ISqliteMigration
{
    public int Version => 13;
    public string Name => "Persist semantic roles for built-in Contact template definitions";

    public void Apply(SQLiteConnection connection)
    {
        if (!TableExists(connection, "BlockDefinitions") ||
            !TableExists(connection, "FieldDefinitions") ||
            !TableExists(connection, "EntityTemplates"))
            return;

        AddColumnIfMissing(connection, "BlockDefinitions", "SystemRole");
        AddColumnIfMissing(connection, "FieldDefinitions", "SystemRole");

        var systemTemplateIds = connection.Table<EntityTemplateRow>()
            .Where(item => item.IsSystem)
            .Select(item => item.Id)
            .ToHashSet();
        if (systemTemplateIds.Count == 0) return;

        var blocks = connection.Table<BlockDefinitionRow>()
            .Where(item => systemTemplateIds.Contains(item.TemplateId))
            .ToList();
        var blockRoles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Coordonnées"] = "contact.details",
            ["Adresse"] = "contact.address",
            ["Commentaires"] = "contact.comments",
            ["Documents"] = "contact.documents"
        };
        foreach (var templateGroup in blocks.GroupBy(item => item.TemplateId))
        {
            foreach (var group in templateGroup.Where(item => string.IsNullOrWhiteSpace(item.SystemRole))
                         .Where(item => blockRoles.ContainsKey(item.Name))
                         .GroupBy(item => blockRoles[item.Name]))
            {
                var candidates = group.ToList();
                if (candidates.Count != 1) continue;
                candidates[0].SystemRole = group.Key;
                connection.Update(candidates[0]);
            }
        }

        var fields = connection.Table<FieldDefinitionRow>()
            .Where(item => systemTemplateIds.Contains(item.TemplateId))
            .ToList();
        var fieldRoles = new Dictionary<(string Label, int Type), string>
        {
            [("TÉLÉPHONE", (int)FieldType.Phone)] = "contact.phone",
            [("E-MAIL", (int)FieldType.Email)] = "contact.email",
            [("EMAIL", (int)FieldType.Email)] = "contact.email",
            [("ADRESSE", (int)FieldType.Address)] = "contact.address-field",
            [("COMMENTAIRE", (int)FieldType.Comment)] = "contact.comment",
            [("DOCUMENT", (int)FieldType.Document)] = "contact.document"
        };
        foreach (var templateGroup in fields.GroupBy(item => item.TemplateId))
        {
            var roleCandidates = templateGroup.Where(item => string.IsNullOrWhiteSpace(item.SystemRole))
                .Where(item => fieldRoles.ContainsKey((item.Label.Trim().ToUpperInvariant(), item.FieldType)))
                .GroupBy(item => fieldRoles[(item.Label.Trim().ToUpperInvariant(), item.FieldType)]);
            foreach (var group in roleCandidates)
            {
                var candidates = group.ToList();
                if (candidates.Count != 1) continue;
                candidates[0].SystemRole = group.Key;
                connection.Update(candidates[0]);
            }
        }
    }

    private static bool TableExists(SQLiteConnection connection, string tableName) =>
        connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = ?", tableName) == 1;

    private static void AddColumnIfMissing(SQLiteConnection connection, string tableName, string columnName)
    {
        if (connection.GetTableInfo(tableName).All(column => column.Name != columnName))
            connection.Execute($"ALTER TABLE {tableName} ADD COLUMN {columnName} TEXT NULL");
    }
}

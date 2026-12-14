using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Moves legacy contact-owned templates from name-based ownership to generic entity references.
/// </summary>
internal sealed class LegacyContactTemplateOwnershipMigration : ISqliteMigration
{
    public int Version => 4;
    public string Name => "Migrate legacy contact template ownership";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        foreach (var template in connection.Table<EntityTemplateRow>().ToList())
        {
            if (template.OwnerEntityId is not null || template.Name == "Fiche client")
            {
                template.IsReusable = false;
                connection.Update(template);
            }
        }

        var records = connection.Table<EntityRecordRow>()
            .Where(record => record.ExternalEntityId != Guid.Empty)
            .ToList();

        foreach (var record in records)
        {
            var template = connection.Find<EntityTemplateRow>(record.TemplateId);
            if (template is null ||
                template.WorkspaceId != record.WorkspaceId ||
                template.OwnerEntityId is not null ||
                template.Name != $"Fiche de {record.ExternalEntityId:N}")
            {
                continue;
            }

            template.OwnerEntityId = record.ExternalEntityId;
            template.OwnerEntityType = "Client";
            template.IsReusable = false;
            connection.Update(template);
        }
    }
}

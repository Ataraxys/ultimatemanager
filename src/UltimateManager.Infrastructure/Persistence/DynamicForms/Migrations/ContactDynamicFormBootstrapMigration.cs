using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms.Migrations;

/// <summary>
/// Seeds the built-in contact template and upgrades existing private contact templates
/// with their meetings block without overwriting user-defined structures.
/// </summary>
internal sealed class ContactDynamicFormBootstrapMigration : ISqliteMigration
{
    public int Version => 5;
    public string Name => "Bootstrap contact dynamic form structures";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        var workspaceId = connection.ExecuteScalar<Guid>(
            "SELECT Id FROM Workspaces ORDER BY CreatedAt LIMIT 1");
        if (workspaceId == Guid.Empty)
            throw new InvalidOperationException("Aucun Workspace actif n'est disponible pour initialiser les fiches Contacts.");

        var systemTemplate = connection.Table<EntityTemplateRow>()
            .Where(template => template.WorkspaceId == workspaceId && template.IsSystem)
            .FirstOrDefault();

        if (systemTemplate is null)
        {
            var now = DateTime.UtcNow;
            systemTemplate = new EntityTemplateRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                Name = "Contact téléphone",
                EntityType = "Client",
                IsReusable = true,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            connection.Insert(systemTemplate);

            var contactBlock = CreateBlock(systemTemplate.Id, "Coordonnées", 0);
            var notesBlock = CreateBlock(systemTemplate.Id, "Notes", 1);
            var meetingsBlock = CreateBlock(systemTemplate.Id, "Rendez-vous", 2);
            connection.Insert(contactBlock);
            connection.Insert(notesBlock);
            connection.Insert(meetingsBlock);

            connection.Insert(CreateField(contactBlock.Id, "Adresse", FieldType.Address, 0));
            connection.Insert(CreateField(contactBlock.Id, "Téléphone", FieldType.Phone, 1));
            connection.Insert(CreateField(contactBlock.Id, "Email", FieldType.Email, 2));
            connection.Insert(CreateField(notesBlock.Id, "Commentaire", FieldType.Comment, 0));
            connection.Insert(CreateField(meetingsBlock.Id, "Agenda", FieldType.Meetings, 0));
        }
        else
        {
            EnsureMeetingsObject(connection, systemTemplate.Id, workspaceId);
        }

        var privateTemplates = connection.Table<EntityTemplateRow>()
            .Where(template => template.WorkspaceId == workspaceId &&
                               (template.OwnerEntityId != null || !template.IsReusable) &&
                               template.EntityType == "Client")
            .ToList();

        foreach (var template in privateTemplates)
            EnsureMeetingsObject(connection, template.Id, workspaceId);
    }

    private static void EnsureMeetingsObject(
        SQLite.SQLiteConnection connection,
        Guid templateId,
        Guid workspaceId)
    {
        var template = connection.Find<EntityTemplateRow>(templateId);
        if (template is null || template.WorkspaceId != workspaceId)
            return;

        var blocks = connection.Table<BlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId).ToList();
        var meetingsBlock = blocks.FirstOrDefault(block =>
            string.Equals(block.Name, "Rendez-vous", StringComparison.OrdinalIgnoreCase));

        if (meetingsBlock is null)
        {
            meetingsBlock = CreateBlock(
                templateId,
                "Rendez-vous",
                blocks.Count == 0 ? 0 : blocks.Max(block => block.DisplayOrder) + 1);
            connection.Insert(meetingsBlock);
        }

        var fields = connection.Table<FieldDefinitionRow>()
            .Where(field => field.BlockDefinitionId == meetingsBlock.Id).ToList();
        if (!fields.Any(field => field.FieldType == (int)FieldType.Meetings))
        {
            connection.Insert(CreateField(
                meetingsBlock.Id,
                "Agenda",
                FieldType.Meetings,
                fields.Count == 0 ? 0 : fields.Max(field => field.DisplayOrder) + 1));
        }

        var records = connection.Table<EntityRecordRow>()
            .Where(record => record.WorkspaceId == workspaceId && record.TemplateId == templateId)
            .ToList();
        foreach (var record in records)
        {
            var hasInstance = connection.Table<BlockInstanceRow>()
                .Any(instance => instance.EntityRecordId == record.Id &&
                                 instance.BlockDefinitionId == meetingsBlock.Id);
            if (!hasInstance)
            {
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = meetingsBlock.Id,
                    Name = meetingsBlock.Name,
                    DisplayOrder = meetingsBlock.DisplayOrder
                });
            }
        }
    }

    private static BlockDefinitionRow CreateBlock(Guid templateId, string name, int order) => new()
    {
        Id = Guid.NewGuid(),
        TemplateId = templateId,
        Name = name,
        DisplayOrder = order
    };

    private static FieldDefinitionRow CreateField(Guid blockId, string label, FieldType type, int order) => new()
    {
        Id = Guid.NewGuid(),
        BlockDefinitionId = blockId,
        Label = label,
        FieldType = (int)type,
        DisplayOrder = order
    };
}

using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Performs idempotent, workspace-scoped bootstrap of built-in contact templates and
/// meetings structures. This is intentionally a per-workspace bootstrap, not a global migration.
/// </summary>
public sealed class SqliteContactDynamicFormBootstrapper : IContactDynamicFormBootstrapper
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDynamicFormBootstrapper(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var workspaceId = _workspaceContext.WorkspaceId;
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

                connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Adresse", FieldType.Address, 0));
                connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Téléphone", FieldType.Phone, 1));
                connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Email", FieldType.Email, 2));
                connection.Insert(CreateField(systemTemplate.Id, notesBlock.Id, "Commentaire", FieldType.Comment, 0));
                connection.Insert(CreateField(systemTemplate.Id, meetingsBlock.Id, "Agenda", FieldType.Meetings, 0));
            }

            var clientTemplates = connection.Table<EntityTemplateRow>()
                .Where(template => template.WorkspaceId == workspaceId &&
                                   template.EntityType == "Client")
                .ToList();

            foreach (var template in clientTemplates)
            {
                EnsureMeetingsObject(connection, template.Id, workspaceId);
                RemoveLegacyAgendaHistoryFields(connection, template.Id);
            }
        }, cancellationToken);
    }

    public async Task EnsureMeetingsObjectAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            EnsureMeetingsObject(connection, templateId, _workspaceContext.WorkspaceId);
            RemoveLegacyAgendaHistoryFields(connection, templateId);
        }, cancellationToken);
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
                templateId,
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

    /// <summary>
    /// Removes the previous, incorrect implementation where Agenda history was
    /// persisted as a dynamic-form field. The history is now a standalone generic List.
    /// </summary>
    private static void RemoveLegacyAgendaHistoryFields(
        SQLite.SQLiteConnection connection,
        Guid templateId)
    {
        var legacyFields = connection.Table<FieldDefinitionRow>()
            .Where(field => field.TemplateId == templateId &&
                            field.FieldType == (int)FieldType.AgendaHistory)
            .ToList();

        foreach (var field in legacyFields)
        {
            var values = connection.Table<FieldValueRow>()
                .Where(value => value.FieldDefinitionId == field.Id)
                .ToList();
            foreach (var value in values)
                connection.Delete(value);

            connection.Delete(field);

            if (field.BlockDefinitionId is not Guid blockId)
                continue;

            var block = connection.Find<BlockDefinitionRow>(blockId);
            if (block is null ||
                !string.Equals(block.Name, "Historique agenda", StringComparison.OrdinalIgnoreCase))
                continue;

            var remainingFields = connection.Table<FieldDefinitionRow>()
                .Where(item => item.BlockDefinitionId == blockId)
                .ToList();
            if (remainingFields.Count > 0)
                continue;

            var instances = connection.Table<BlockInstanceRow>()
                .Where(instance => instance.BlockDefinitionId == blockId)
                .ToList();
            foreach (var instance in instances)
                connection.Delete(instance);

            connection.Delete(block);
        }
    }

    private static BlockDefinitionRow CreateBlock(Guid templateId, string name, int order) => new()
    {
        Id = Guid.NewGuid(),
        TemplateId = templateId,
        Name = name,
        DisplayOrder = order
    };

    private static FieldDefinitionRow CreateField(Guid templateId, Guid blockId, string label, FieldType type, int order) => new()
    {
        Id = Guid.NewGuid(),
        BlockDefinitionId = blockId,
        TemplateId = templateId,
        Label = label,
        FieldType = (int)type,
        DisplayOrder = order
    };
}

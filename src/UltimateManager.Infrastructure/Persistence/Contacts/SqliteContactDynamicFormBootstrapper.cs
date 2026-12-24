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

            else
            {
                EnsureMeetingsObject(connection, systemTemplate.Id, workspaceId);
            }
            EnsureAgendaHistoryObject(connection, systemTemplate.Id, workspaceId);

            var privateTemplates = connection.Table<EntityTemplateRow>()
                .Where(template => template.WorkspaceId == workspaceId &&
                                   (template.OwnerEntityId != null || !template.IsReusable) &&
                                   template.EntityType == "Client")
                .ToList();

            foreach (var template in privateTemplates)
            {
                EnsureMeetingsObject(connection, template.Id, workspaceId);
                EnsureAgendaHistoryObject(connection, template.Id, workspaceId);
            }
        }, cancellationToken);
    }

    public async Task EnsureMeetingsObjectAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            EnsureMeetingsObject(connection, templateId, _workspaceContext.WorkspaceId);
            EnsureAgendaHistoryObject(connection, templateId, _workspaceContext.WorkspaceId);
        }, cancellationToken);
    }

    private static void EnsureAgendaHistoryObject(
        SQLite.SQLiteConnection connection,
        Guid templateId,
        Guid workspaceId)
    {
        var template = connection.Find<EntityTemplateRow>(templateId);
        if (template is null || template.WorkspaceId != workspaceId ||
            !string.Equals(template.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
            return;

        var hasMeetingsObject = connection.Table<FieldDefinitionRow>()
            .Any(field => field.TemplateId == templateId &&
                          field.FieldType == (int)FieldType.Meetings);
        if (!hasMeetingsObject)
            return;

        var existingField = connection.Table<FieldDefinitionRow>()
            .FirstOrDefault(field => field.TemplateId == templateId &&
                                     field.FieldType == (int)FieldType.AgendaHistory);
        if (existingField is not null)
        {
            if (string.Equals(existingField.Label, "Historique agenda", StringComparison.OrdinalIgnoreCase))
            {
                existingField.Label = "Rendez-vous associés";
                connection.Update(existingField);
            }
            if (existingField.BlockDefinitionId is Guid existingBlockId)
            {
                var existingBlock = connection.Find<BlockDefinitionRow>(existingBlockId);
                if (existingBlock is not null && existingBlock.TemplateId == templateId)
                    EnsureBlockInstances(connection, workspaceId, templateId, existingBlock);
            }
            return;
        }

        var blocks = connection.Table<BlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId)
            .ToList();
        var historyBlock = blocks.FirstOrDefault(block =>
            string.Equals(block.Name, "Historique agenda", StringComparison.OrdinalIgnoreCase));
        if (historyBlock is null)
        {
            historyBlock = CreateBlock(
                templateId,
                "Historique agenda",
                blocks.Count == 0 ? 0 : blocks.Max(block => block.DisplayOrder) + 1);
            connection.Insert(historyBlock);
        }

        var fields = connection.Table<FieldDefinitionRow>()
            .Where(field => field.BlockDefinitionId == historyBlock.Id)
            .ToList();
        connection.Insert(CreateField(
            templateId,
            historyBlock.Id,
            "Rendez-vous associés",
            FieldType.AgendaHistory,
            fields.Count == 0 ? 0 : fields.Max(field => field.DisplayOrder) + 1));

        EnsureBlockInstances(connection, workspaceId, templateId, historyBlock);
    }

    private static void EnsureBlockInstances(
        SQLite.SQLiteConnection connection,
        Guid workspaceId,
        Guid templateId,
        BlockDefinitionRow block)
    {
        var records = connection.Table<EntityRecordRow>()
            .Where(record => record.WorkspaceId == workspaceId && record.TemplateId == templateId)
            .ToList();
        foreach (var record in records)
        {
            var hasInstance = connection.Table<BlockInstanceRow>()
                .Any(instance => instance.EntityRecordId == record.Id &&
                                 instance.BlockDefinitionId == block.Id);
            if (!hasInstance)
            {
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                });
            }
        }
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

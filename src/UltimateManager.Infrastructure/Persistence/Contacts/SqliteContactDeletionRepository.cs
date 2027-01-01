using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Transactional SQLite deletion adapter for a contact and its owned dynamic-form data.
/// Persistence rows are local to Infrastructure; no MAUI model types cross this boundary.
/// </summary>
public sealed class SqliteContactDeletionRepository : IContactDeletionRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDeletionRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task DeleteAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var contact = connection.Find<ContactRow>(contactId);
            if (contact is null || contact.WorkspaceId != _workspaceContext.WorkspaceId)
                return;

            connection.Execute(
                "DELETE FROM ClientTags WHERE WorkspaceId = ? AND ClientId = ?",
                _workspaceContext.WorkspaceId,
                contact.Id);

            var meetingsTableExists = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Meetings'") > 0;
            if (meetingsTableExists)
            {
                connection.Execute(
                    "UPDATE Meetings SET ContactId = NULL WHERE WorkspaceId = ? AND ContactId = ?",
                    _workspaceContext.WorkspaceId, contact.Id);
            }

            var records = connection.Table<ContactEntityRecordRow>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId &&
                                 record.EntityType == "Client" &&
                                 record.ExternalEntityId == contact.Id)
                .ToList();
            var templateIds = records.Select(record => record.TemplateId).Distinct().ToList();

            foreach (var record in records)
            {
                connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ?", record.Id);
                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                connection.Delete(record);
            }

            var privateTemplateName = $"Fiche de {contact.Id:N}";
            var privateTemplates = connection.Table<ContactEntityTemplateRow>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                    ((template.OwnerEntityId == contact.Id && template.OwnerEntityType == "Client") ||
                     (template.OwnerEntityId == null && template.Name == privateTemplateName)))
                .ToList();

            foreach (var template in privateTemplates.Where(template =>
                         (template.OwnerEntityId == contact.Id && template.OwnerEntityType == "Client") ||
                         templateIds.Contains(template.Id)))
            {
                if (connection.Table<ContactEntityRecordRow>().Any(record => record.TemplateId == template.Id) ||
                    HasRemainingDefinitionReferences(connection, template.Id))
                    continue;

                DeleteTemplateDefinitions(connection, template.Id);
                connection.Delete(template);
            }

            connection.Delete(contact);
        }, cancellationToken);
    }

    private static bool HasRemainingDefinitionReferences(SQLiteConnection connection, Guid templateId)
    {
        var blockIds = connection.Table<ContactBlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId)
            .Select(block => block.Id)
            .ToHashSet();
        // TemplateId is the canonical owner, while BlockDefinitionId keeps the
        // reference check safe for older rows whose template ownership was not populated.
        // Materialize first: sqlite-net cannot reliably translate HashSet.Contains
        // inside its expression tree, especially for nullable legacy foreign keys.
        var fieldIds = connection.Table<ContactFieldDefinitionRow>()
            .ToList()
            .Where(field => field.TemplateId == templateId || blockIds.Contains(field.BlockDefinitionId))
            .Select(field => field.Id)
            .ToHashSet();

        var blockInstances = connection.Table<BlockInstanceRow>().ToList();
        if (blockInstances.Any(instance => blockIds.Contains(instance.BlockDefinitionId)))
            return true;

        var fieldValues = connection.Table<FieldValueRow>().ToList();
        return fieldValues.Any(value => fieldIds.Contains(value.FieldDefinitionId));
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<ContactBlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId)
            .ToList();

        // Delete every definition owned by this private template, including standalone
        // fields whose BlockDefinitionId is null. Record values were removed by record ID
        // before this method is called, and templates still referenced by another record
        // are retained by the caller.
        connection.Execute(
            "DELETE FROM FieldDefinitions WHERE TemplateId = ? OR BlockDefinitionId IN " +
            "(SELECT Id FROM BlockDefinitions WHERE TemplateId = ?)",
            templateId, templateId);

        foreach (var block in blocks)
        {
            connection.Delete(block);
        }
    }
}

[Table("EntityRecords")]
internal sealed class ContactEntityRecordRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    [Indexed] public Guid ExternalEntityId { get; set; }
    public string EntityType { get; set; } = "Client";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("EntityTemplates")]
internal sealed class ContactEntityTemplateRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public Guid? OwnerEntityId { get; set; }
    public string OwnerEntityType { get; set; } = string.Empty;
    public bool IsReusable { get; set; } = true;
    public bool IsSystem { get; set; }
    public string Name { get; set; } = string.Empty;
    public string EntityType { get; set; } = "Entity";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("BlockDefinitions")]
internal sealed class ContactBlockDefinitionRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
}

[Table("FieldDefinitions")]
internal sealed class ContactFieldDefinitionRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid TemplateId { get; set; }
    [Indexed] public Guid BlockDefinitionId { get; set; }
    public string Label { get; set; } = string.Empty;
    public int FieldType { get; set; }
    public int DisplayOrder { get; set; }
    public string OptionsJson { get; set; } = "[]";
}

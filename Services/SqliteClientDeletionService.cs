using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns transactional removal of a contact and its contact-owned persistence graph.
/// </summary>
internal sealed class SqliteClientDeletionService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteClientDeletionService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
    }

    internal async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var client = connection.Find<Client>(id);
            if (client is null || client.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                return;
            }

            var meetingsTableExists = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Meetings'") > 0;
            if (meetingsTableExists)
            {
                connection.Execute("UPDATE Meetings SET ContactId = NULL WHERE WorkspaceId = ? AND ContactId = ?",
                    _workspaceContext.WorkspaceId, client.Id);
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId &&
                                 record.ExternalEntityId == client.Id)
                .ToList();
            var templateIds = records.Select(record => record.TemplateId).Distinct().ToList();
            foreach (var record in records)
            {
                connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ?", record.Id);
                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                connection.Delete(record);
            }

            var privateTemplateName = $"Fiche de {client.Id:N}";
            var privateTemplates = connection.Table<EntityTemplate>()
                .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                                   ((template.OwnerEntityId == client.Id && template.OwnerEntityType == "Client") ||
                                    (template.OwnerEntityId == null && template.Name == privateTemplateName)))
                .ToList();
            foreach (var template in privateTemplates.Where(template =>
                         (template.OwnerEntityId == client.Id && template.OwnerEntityType == "Client") || templateIds.Contains(template.Id)))
            {
                if (connection.Table<EntityRecord>().Any(record => record.TemplateId == template.Id))
                {
                    continue;
                }

                DeleteTemplateDefinitions(connection, template.Id);
                connection.Delete(template);
            }

            connection.Delete(client);
        }, cancellationToken);
        await RegenerateBackupAsync(cancellationToken);
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .ToList();
        foreach (var block in blocks)
        {
            var fieldIds = connection.Table<FieldDefinition>()
                .Where(field => field.BlockDefinitionId == block.Id)
                .ToList()
                .Select(field => field.Id)
                .ToArray();
            foreach (var fieldId in fieldIds)
            {
                connection.Execute("DELETE FROM FieldValues WHERE FieldDefinitionId = ?", fieldId);
            }

            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
        }
    }
}

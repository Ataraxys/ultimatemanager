using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class SqliteClientDetailsPersistenceService(
    ISqliteDatabase database,
    IWorkspaceContext workspaceContext,
    IClientBackupService clientBackupService,
    IAutomaticBackupService automaticBackupService) : IClientDetailsPersistenceService
{
    private readonly ISqliteDatabase _database = database;
    private readonly IWorkspaceContext _workspaceContext = workspaceContext;
    private readonly IClientBackupService _clientBackupService = clientBackupService;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;

    public async Task SaveAsync(
        Client client,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(fieldValues);
        if (client.Id == Guid.Empty || recordId == Guid.Empty)
        {
            throw new ArgumentException("L’identifiant du client et de sa fiche sont requis.");
        }

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.InitializeAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existingClient = connection.Find<Client>(client.Id);
            if (existingClient is null || existingClient.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le client n’existe pas dans l’espace de travail actif.");
            }

            var record = connection.Find<EntityRecord>(recordId);
            if (record is null ||
                record.WorkspaceId != _workspaceContext.WorkspaceId ||
                record.ExternalEntityId != client.Id)
            {
                throw new InvalidOperationException("La fiche dynamique n’appartient pas au client et à l’espace actifs.");
            }

            client.WorkspaceId = existingClient.WorkspaceId;
            client.CreatedAt = existingClient.CreatedAt;
            client.UpdatedAt = DateTime.UtcNow;
            if (connection.Update(client) != 1)
            {
                throw new InvalidOperationException("La mise à jour du client n’a modifié aucune ligne SQLite.");
            }

            foreach (var (fieldDefinitionId, valueJson) in fieldValues)
            {
                var field = connection.Find<FieldDefinition>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<BlockDefinition>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
                if (template is null ||
                    template.WorkspaceId != _workspaceContext.WorkspaceId ||
                    template.Id != record.TemplateId)
                {
                    throw new InvalidOperationException("La fiche ou l’un de ses champs n’existe pas dans l’espace actif.");
                }

                var existingValue = connection.Table<FieldValue>()
                    .Where(item => item.EntityRecordId == recordId && item.FieldDefinitionId == fieldDefinitionId)
                    .OrderByDescending(item => item.UpdatedAt)
                    .ThenBy(item => item.Id)
                    .FirstOrDefault();
                if (existingValue is null)
                {
                    connection.Insert(new FieldValue
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson,
                        DateTime.UtcNow,
                        existingValue.Id,
                        recordId,
                        fieldDefinitionId);
                    if (updated != 1)
                    {
                        throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                }
            }

            record.UpdatedAt = DateTime.UtcNow;
            connection.Update(record);
        }, cancellationToken);

        var workspaceClients = await _database.ReadAsync(connection => connection.Table<Client>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId)
            .ToListAsync(), cancellationToken);
        await _clientBackupService.RegenerateAsync(workspaceClients, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }
}

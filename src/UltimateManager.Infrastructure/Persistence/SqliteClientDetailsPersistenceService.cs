using SQLite;
using UltimateManager.Application.Backups;
using UltimateManager.Application.Clients;
using UltimateManager.Application.Workspaces;
using UltimateManager.Domain.Clients;
using UltimateManager.Infrastructure.Persistence.Entities;
using UltimateManager.Infrastructure.Persistence.Mappers;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Atomically persists the contact aggregate and its dynamic field values.
/// The SQL adapter validates ownership without leaking SQLite rows to Application.
/// </summary>
public sealed class SqliteClientDetailsPersistenceService(
    ISqliteDatabase database,
    IWorkspaceContext workspaceContext,
    IAutomaticBackupService automaticBackupService) : IClientDetailsPersistenceService
{
    private readonly ISqliteDatabase _database = database;
    private readonly IWorkspaceContext _workspaceContext = workspaceContext;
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
            var existingClient = connection.Find<ClientRow>(client.Id);
            if (existingClient is null || existingClient.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le client n’existe pas dans l’espace de travail actif.");
            }

            var record = connection.Query<EntityRecordReference>(
                "SELECT Id, WorkspaceId, TemplateId, ExternalEntityId FROM EntityRecords WHERE Id = ?",
                recordId).SingleOrDefault();
            if (record is null ||
                record.WorkspaceId != _workspaceContext.WorkspaceId ||
                record.ExternalEntityId != client.Id)
            {
                throw new InvalidOperationException("La fiche dynamique n’appartient pas au client et à l’espace actifs.");
            }

            client.WorkspaceId = existingClient.WorkspaceId;
            client.CreatedAt = existingClient.CreatedAt;
            client.UpdatedAt = DateTime.UtcNow;
            if (connection.Update(ClientMapper.ToRow(client)) != 1)
            {
                throw new InvalidOperationException("La mise à jour du client n’a modifié aucune ligne SQLite.");
            }

            foreach (var (fieldDefinitionId, valueJson) in fieldValues)
            {
                var fieldExists = connection.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM FieldDefinitions f " +
                    "INNER JOIN BlockDefinitions b ON b.Id = f.BlockDefinitionId " +
                    "INNER JOIN EntityTemplates t ON t.Id = b.TemplateId " +
                    "WHERE f.Id = ? AND t.Id = ? AND t.WorkspaceId = ?",
                    fieldDefinitionId,
                    record.TemplateId,
                    _workspaceContext.WorkspaceId);
                if (fieldExists != 1)
                {
                    throw new InvalidOperationException("La fiche ou l’un de ses champs n’existe pas dans l’espace actif.");
                }

                var existingValue = connection.Query<FieldValueReference>(
                    "SELECT Id FROM FieldValues WHERE EntityRecordId = ? AND FieldDefinitionId = ? ORDER BY UpdatedAt DESC LIMIT 1",
                    recordId,
                    fieldDefinitionId).FirstOrDefault();
                var now = DateTime.UtcNow;
                if (existingValue is null)
                {
                    connection.Execute(
                        "INSERT INTO FieldValues (Id, EntityRecordId, FieldDefinitionId, ValueJson, UpdatedAt) VALUES (?, ?, ?, ?, ?)",
                        Guid.NewGuid(),
                        recordId,
                        fieldDefinitionId,
                        valueJson,
                        now);
                }
                else
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson,
                        now,
                        existingValue.Id,
                        recordId,
                        fieldDefinitionId);
                    if (updated != 1)
                    {
                        throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                }
            }

            var recordUpdated = connection.Execute(
                "UPDATE EntityRecords SET UpdatedAt = ? WHERE Id = ? AND WorkspaceId = ? AND ExternalEntityId = ?",
                DateTime.UtcNow,
                recordId,
                _workspaceContext.WorkspaceId,
                client.Id);
            if (recordUpdated != 1)
            {
                throw new InvalidOperationException("La mise à jour de la fiche dynamique n’a modifié aucune ligne SQLite.");
            }
        }, cancellationToken);

        // The transaction has committed; cancellation must not turn a successful save into a reported failure.
        await _automaticBackupService.SaveAfterChangeAsync(CancellationToken.None);
    }

    private sealed class EntityRecordReference
    {
        public Guid Id { get; set; }
        public Guid WorkspaceId { get; set; }
        public Guid TemplateId { get; set; }
        public Guid ExternalEntityId { get; set; }
    }

    private sealed class FieldValueReference
    {
        public Guid Id { get; set; }
    }
}

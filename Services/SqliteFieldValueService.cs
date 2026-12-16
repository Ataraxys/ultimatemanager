using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Persiste les valeurs des champs d'une fiche dynamique dans une transaction.
/// </summary>
internal sealed class SqliteFieldValueService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitializedAsync;

    public SqliteFieldValueService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitializedAsync)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitializedAsync = ensureInitializedAsync;
    }

    public Task SaveFieldValueAsync(
        Guid recordId,
        Guid fieldDefinitionId,
        string valueJson,
        CancellationToken cancellationToken = default) =>
        SaveFieldValuesAsync(
            recordId,
            new Dictionary<Guid, string> { [fieldDefinitionId] = valueJson },
            cancellationToken);

    public async Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitializedAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (values.Count == 0)
        {
            return;
        }

        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<EntityRecord>(recordId);
            if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");
            }

            foreach (var (fieldDefinitionId, valueJson) in values)
            {
                var field = connection.Find<FieldDefinition>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<BlockDefinition>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
                if (template is null ||
                    template.WorkspaceId != _workspaceContext.WorkspaceId ||
                    template.Id != record.TemplateId)
                {
                    throw new InvalidOperationException("La fiche ou le champ demandé n’existe pas dans cet espace de travail.");
                }

                var value = connection.Table<FieldValue>()
                    .Where(item => item.EntityRecordId == recordId && item.FieldDefinitionId == fieldDefinitionId)
                    .FirstOrDefault();
                if (value is null)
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
                        value.Id,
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
    }
}

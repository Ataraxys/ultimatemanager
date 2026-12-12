using UltimateManager.Application.DynamicForms;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.Infrastructure.Persistence.DynamicForms;

/// <summary>
/// Transactional SQLite writer for dynamic field values. Workspace and template
/// ownership are revalidated inside the write transaction to prevent cross-workspace
/// writes and stale UI state from bypassing the boundary.
/// </summary>
public sealed class SqliteDynamicFormCommands : IDynamicFormCommands
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IDynamicFormQueries _queries;

    public SqliteDynamicFormCommands(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormQueries queries)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _queries = queries;
    }

    public async Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        cancellationToken.ThrowIfCancellationRequested();

        if (values.Count == 0)
            return;

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);

        // The query adapter owns the additive, legacy-compatible schema initialization.
        // Calling it before the transaction guarantees all dynamic-form tables/columns exist.
        var existingRecord = await _queries.GetRecordAsync(recordId, cancellationToken);
        if (existingRecord is null)
            throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");

        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<DynamicRecordRow>(recordId);
            if (record is null || record.WorkspaceId != workspaceId)
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");

            foreach (var (fieldDefinitionId, valueJson) in values)
            {
                var field = connection.Find<DynamicFieldRow>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);

                if (template is null ||
                    template.WorkspaceId != workspaceId ||
                    template.Id != record.TemplateId)
                {
                    throw new InvalidOperationException(
                        "La fiche ou le champ demandé n’existe pas dans cet espace de travail.");
                }

                var currentValue = connection.Table<DynamicFieldValueRow>()
                    .Where(item => item.EntityRecordId == recordId &&
                                   item.FieldDefinitionId == fieldDefinitionId)
                    .OrderByDescending(item => item.UpdatedAt)
                    .ThenBy(item => item.Id)
                    .FirstOrDefault();

                var now = DateTime.UtcNow;
                if (currentValue is null)
                {
                    connection.Insert(new DynamicFieldValueRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = now
                    });
                }
                else
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson,
                        now,
                        currentValue.Id,
                        recordId,
                        fieldDefinitionId);
                    if (updated != 1)
                    {
                        throw new InvalidOperationException(
                            "La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                }
            }

            record.UpdatedAt = DateTime.UtcNow;
            connection.Update(record);
        }, cancellationToken);
    }
}

using UltimateManager.Domain.DynamicForms;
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
    private readonly SqliteDynamicFormSchemaInitializer _schemaInitializer;

    public SqliteDynamicFormCommands(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        SqliteDynamicFormSchemaInitializer schemaInitializer)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _schemaInitializer = schemaInitializer;
    }

    public async Task<DynamicBlockDto> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du bloc est obligatoire.", nameof(name));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicBlockRow? created = null;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            created = new DynamicBlockRow
            {
                Id = Guid.NewGuid(),
                TemplateId = template.Id,
                Name = name.Trim(),
                DisplayOrder = connection.Table<DynamicBlockRow>()
                    .Where(item => item.TemplateId == template.Id)
                    .Count()
            };
            connection.Insert(created);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);

        return new DynamicBlockDto(created!.Id, created.Name, created.DisplayOrder, Array.Empty<DynamicFieldDto>());
    }

    public async Task<DynamicFieldDto> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        string optionsJson = "[]",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Le libellé du champ est obligatoire.", nameof(label));

        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        DynamicFieldRow? created = null;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            created = new DynamicFieldRow
            {
                Id = Guid.NewGuid(),
                LogicalId = Guid.NewGuid(),
                BlockDefinitionId = block.Id,
                Label = label.Trim(),
                FieldType = fieldType,
                DisplayOrder = connection.Table<DynamicFieldRow>()
                    .Where(item => item.BlockDefinitionId == block.Id)
                    .Count(),
                OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? "[]" : optionsJson
            };
            connection.Insert(created);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);

        return new DynamicFieldDto(
            created!.Id,
            created.LogicalId,
            created.Label,
            created.FieldType,
            created.DisplayOrder,
            created.OptionsJson);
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

        // Reads and writes share the same additive schema initializer.
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);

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

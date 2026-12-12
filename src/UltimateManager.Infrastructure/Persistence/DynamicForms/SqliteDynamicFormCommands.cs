using SQLite;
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

    public async Task UpdateBlockAsync(
        Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du bloc est obligatoire.", nameof(name));
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            block.Name = name.Trim();
            block.DisplayOrder = displayOrder;
            connection.Update(block);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task UpdateFieldAsync(
        Guid fieldId, string label, FieldType fieldType, int displayOrder, string optionsJson,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(label))
            throw new ArgumentException("Le libellé du champ est obligatoire.", nameof(label));
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = connection.Find<DynamicFieldRow>(fieldId);
            var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (field is null || block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");

            if (field.FieldType != fieldType)
            {
                var hasValues = connection.Table<DynamicFieldValueRow>()
                    .Any(value => value.FieldDefinitionId == fieldId);
                if (hasValues)
                    throw new InvalidOperationException(
                        "Le type de ce champ ne peut pas être changé tant que des valeurs existent. Videz ou migrez les valeurs avant de réessayer.");
            }

            field.Label = label.Trim();
            field.FieldType = fieldType;
            field.DisplayOrder = displayOrder;
            field.OptionsJson = string.IsNullOrWhiteSpace(optionsJson) ? "[]" : optionsJson;
            connection.Update(field);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            EnsureTemplateHasAtMostOneRecord(connection, template.Id);

            connection.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                template.Id, block.Id);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
            NormalizeBlockOrder(connection, template.Id);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = connection.Find<DynamicFieldRow>(fieldId);
            var block = field is null ? null : connection.Find<DynamicBlockRow>(field.BlockDefinitionId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (field is null || block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            EnsureTemplateHasAtMostOneRecord(connection, template.Id);

            connection.Execute(
                "DELETE FROM FieldValues WHERE FieldDefinitionId = ? " +
                "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?)",
                field.Id, template.Id);
            connection.Delete(field);
            NormalizeFieldOrder(connection, block.Id);
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task MoveBlockAsync(
        Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<DynamicTemplateRow>(templateId);
            if (template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            var blocks = connection.Table<DynamicBlockRow>()
                .Where(item => item.TemplateId == templateId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(blocks, item => item.Id == blockId, offset);
            for (var index = 0; index < blocks.Count; index++)
            {
                blocks[index].DisplayOrder = index;
                connection.Update(blocks[index]);
            }
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    public async Task MoveFieldAsync(
        Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await _schemaInitializer.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = connection.Find<DynamicBlockRow>(blockId);
            var template = block is null ? null : connection.Find<DynamicTemplateRow>(block.TemplateId);
            if (block is null || template is null || template.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            if (template.IsSystem)
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            var fields = connection.Table<DynamicFieldRow>()
                .Where(item => item.BlockDefinitionId == blockId)
                .OrderBy(item => item.DisplayOrder).ToList();
            MoveItem(fields, item => item.Id == fieldId, offset);
            for (var index = 0; index < fields.Count; index++)
            {
                fields[index].DisplayOrder = index;
                connection.Update(fields[index]);
            }
            template.UpdatedAt = DateTime.UtcNow;
            connection.Update(template);
        }, cancellationToken);
    }

    private static void EnsureTemplateHasAtMostOneRecord(SQLiteConnection connection, Guid templateId)
    {
        var records = connection.Table<DynamicRecordRow>()
            .Where(record => record.TemplateId == templateId).ToList();
        if (records.Count > 1)
            throw new InvalidOperationException(
                "La structure est utilisée par plusieurs fiches. Clonez le template avant de supprimer des blocs ou champs.");
    }

    private static void NormalizeBlockOrder(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<DynamicBlockRow>()
            .Where(item => item.TemplateId == templateId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < blocks.Count; index++)
        {
            blocks[index].DisplayOrder = index;
            connection.Update(blocks[index]);
        }
    }

    private static void NormalizeFieldOrder(SQLiteConnection connection, Guid blockId)
    {
        var fields = connection.Table<DynamicFieldRow>()
            .Where(item => item.BlockDefinitionId == blockId)
            .OrderBy(item => item.DisplayOrder).ToList();
        for (var index = 0; index < fields.Count; index++)
        {
            fields[index].DisplayOrder = index;
            connection.Update(fields[index]);
        }
    }

    private static void MoveItem<T>(IList<T> items, Func<T, bool> predicate, int offset)
    {
        var currentIndex = -1;
        for (var index = 0; index < items.Count; index++)
            if (predicate(items[index])) { currentIndex = index; break; }
        if (currentIndex < 0)
            throw new InvalidOperationException("L’élément demandé n’existe pas dans ce parent.");
        var targetIndex = Math.Clamp(currentIndex + offset, 0, items.Count - 1);
        if (currentIndex == targetIndex) return;
        var item = items[currentIndex];
        items.RemoveAt(currentIndex);
        items.Insert(targetIndex, item);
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

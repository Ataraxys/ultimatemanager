using SQLite;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns transactional mutations of template structure (blocks and fields).
/// It shares the application database coordinator and workspace boundary.
/// </summary>
internal sealed class SqliteDynamicFormStructureService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplate;

    public SqliteDynamicFormStructureService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitialized,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplate)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _getTemplate = getTemplate;
    }

    private Task EnsureInitializedAsync(CancellationToken cancellationToken) =>
        _ensureInitialized(cancellationToken);

    internal async Task<BlockDefinition> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<EntityTemplate>(templateId), cancellationToken);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        if (template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var block = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = template.Id,
            Name = name.Trim(),
            DisplayOrder = 0
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>()
                .Where(item => item.TemplateId == template.Id)
                .Count();
            connection.Insert(block);
            TouchTemplate(connection, template.Id);
        }, cancellationToken);
        return block;
    }

    internal async Task<FieldDefinition> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken = default)
    {
        var block = await GetBlockInWorkspaceAsync(blockId, cancellationToken)
            ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
        var field = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = block.Id,
            Label = label.Trim(),
            FieldType = fieldType,
            DisplayOrder = 0
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            field.DisplayOrder = connection.Table<FieldDefinition>()
                .Where(item => item.BlockDefinitionId == block.Id)
                .Count();
            connection.Insert(field);
            TouchTemplateForBlock(connection, block.Id);
        }, cancellationToken);
        return field;
    }

    internal async Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = GetBlockInWorkspace(connection, block.Id, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            existing.Name = block.Name.Trim();
            existing.DisplayOrder = block.DisplayOrder;
            connection.Update(existing);
            TouchTemplateForBlock(connection, existing.Id);
        }, cancellationToken);
    }

    internal async Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = GetFieldInWorkspace(connection, field.Id, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            existing.Label = field.Label.Trim();
            if (existing.FieldType != field.FieldType)
            {
                var values = connection.Table<FieldValue>()
                    .Where(value => value.FieldDefinitionId == existing.Id)
                    .ToList();
                foreach (var value in values)
                {
                    value.ValueJson = DynamicFormFieldValueConverter.Convert(existing.FieldType, field.FieldType, value.ValueJson);
                    value.UpdatedAt = DateTime.UtcNow;
                    connection.Update(value);
                }
            }
            existing.FieldType = field.FieldType;
            existing.OptionsJson = field.OptionsJson;
            existing.DisplayOrder = field.DisplayOrder;
            connection.Update(existing);
            TouchTemplateForField(connection, existing.Id);
        }, cancellationToken);
    }

    internal async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = GetBlockInWorkspace(connection, blockId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            EnsureTemplateHasAtMostOneRecord(connection, block.TemplateId);
            DeleteFieldValuesForBlock(connection, block);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
            NormalizeBlockOrder(connection, block.TemplateId);
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    internal async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var field = GetFieldInWorkspace(connection, fieldId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le champ demandé n’existe pas dans cet espace de travail.");
            var block = connection.Find<BlockDefinition>(field.BlockDefinitionId)!;
            EnsureTemplateHasAtMostOneRecord(connection, block.TemplateId);
            DeleteFieldValuesForField(connection, block.TemplateId, field.Id);
            connection.Delete(field);
            NormalizeFieldOrder(connection, field.BlockDefinitionId);
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    internal async Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
            {
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
            }
            if (template.IsSystem)
            {
                throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
            }

            var blocks = connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == templateId)
                .OrderBy(block => block.DisplayOrder)
                .ToList();
            MoveItem<BlockDefinition>(blocks, block => block.Id == blockId, offset);
            for (var index = 0; index < blocks.Count; index++)
            {
                blocks[index].DisplayOrder = index;
                connection.Update(blocks[index]);
            }
            TouchTemplate(connection, templateId);
        }, cancellationToken);
    }

    internal async Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var block = GetBlockInWorkspace(connection, blockId, _workspaceContext.WorkspaceId)
                ?? throw new InvalidOperationException("Le bloc demandé n’existe pas dans cet espace de travail.");
            var fields = connection.Table<FieldDefinition>()
                .Where(field => field.BlockDefinitionId == block.Id)
                .OrderBy(field => field.DisplayOrder)
                .ToList();
            MoveItem<FieldDefinition>(fields, field => field.Id == fieldId, offset);
            for (var index = 0; index < fields.Count; index++)
            {
                fields[index].DisplayOrder = index;
                connection.Update(fields[index]);
            }
            TouchTemplate(connection, block.TemplateId);
        }, cancellationToken);
    }

    private async Task<BlockDefinition?> GetBlockInWorkspaceAsync(Guid blockId, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var block = await connection.FindAsync<BlockDefinition>(blockId);
            if (block is null)
            {
                return null;
            }

            var template = await connection.FindAsync<EntityTemplate>(block.TemplateId);
            return template?.WorkspaceId == _workspaceContext.WorkspaceId && !template.IsSystem ? block : null;
        }, cancellationToken);
    }

    private async Task<FieldDefinition?> GetFieldInWorkspaceAsync(Guid fieldId, CancellationToken cancellationToken)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var field = await connection.FindAsync<FieldDefinition>(fieldId);
            if (field is null)
            {
                return null;
            }

            var block = await connection.FindAsync<BlockDefinition>(field.BlockDefinitionId);
            var template = block is null ? null : await connection.FindAsync<EntityTemplate>(block.TemplateId);
            return template?.WorkspaceId == _workspaceContext.WorkspaceId ? field : null;
        }, cancellationToken);
    }

    private static BlockDefinition? GetBlockInWorkspace(
        SQLiteConnection connection,
        Guid blockId,
        Guid workspaceId)
    {
        var block = connection.Find<BlockDefinition>(blockId);
        var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
        return template?.WorkspaceId == workspaceId && template.IsSystem == false ? block : null;
    }

    private static FieldDefinition? GetFieldInWorkspace(
        SQLiteConnection connection,
        Guid fieldId,
        Guid workspaceId)
    {
        var field = connection.Find<FieldDefinition>(fieldId);
        return field is not null && GetBlockInWorkspace(connection, field.BlockDefinitionId, workspaceId) is not null
            ? field
            : null;
    }

    private void TouchTemplate(SQLiteConnection connection, Guid templateId)
    {
        var template = connection.Find<EntityTemplate>(templateId);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
        {
            return;
        }

        template.UpdatedAt = DateTime.UtcNow;
        connection.Update(template);
    }

    private void TouchTemplateForBlock(SQLiteConnection connection, Guid blockId)
    {
        var block = connection.Find<BlockDefinition>(blockId);
        if (block is not null)
        {
            TouchTemplate(connection, block.TemplateId);
        }
    }

    private void TouchTemplateForField(SQLiteConnection connection, Guid fieldId)
    {
        var field = connection.Find<FieldDefinition>(fieldId);
        if (field is not null)
        {
            TouchTemplateForBlock(connection, field.BlockDefinitionId);
        }
    }

    private void EnsureTemplateHasAtMostOneRecord(SQLiteConnection connection, Guid templateId)
    {
        var records = connection.Table<EntityRecord>()
            .Where(record => record.TemplateId == templateId)
            .ToList();
        if (records.Count > 1 || records.Any(record => record.WorkspaceId != _workspaceContext.WorkspaceId))
        {
            throw new InvalidOperationException(
                "La structure est utilisée par plusieurs fiches. Clonez le template avant de supprimer des blocs ou champs.");
        }
    }

    private static void DeleteFieldValuesForBlock(SQLiteConnection connection, BlockDefinition block)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
            "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
            block.TemplateId,
            block.Id);
    }

    private static void DeleteFieldValuesForField(SQLiteConnection connection, Guid templateId, Guid fieldId)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE FieldDefinitionId = ? " +
            "AND EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?)",
            fieldId,
            templateId);
    }

    private static void NormalizeBlockOrder(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .OrderBy(block => block.DisplayOrder)
            .ToList();
        for (var index = 0; index < blocks.Count; index++)
        {
            blocks[index].DisplayOrder = index;
            connection.Update(blocks[index]);
        }
    }

    private static void NormalizeFieldOrder(SQLiteConnection connection, Guid blockId)
    {
        var fields = connection.Table<FieldDefinition>()
            .Where(field => field.BlockDefinitionId == blockId)
            .OrderBy(field => field.DisplayOrder)
            .ToList();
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
        {
            if (predicate(items[index]))
            {
                currentIndex = index;
                break;
            }
        }
        if (currentIndex < 0)
        {
            throw new InvalidOperationException("L’élément demandé n’existe pas.");
        }

        var targetIndex = Math.Clamp(currentIndex + offset, 0, items.Count - 1);
        if (currentIndex == targetIndex)
        {
            return;
        }

        var item = items[currentIndex];
        items.RemoveAt(currentIndex);
        items.Insert(targetIndex, item);
    }

    internal async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<BlockTemplate>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId)
            .OrderBy(item => item.Name)
            .ToListAsync(), cancellationToken);
        var result = new List<BlockTemplateDefinition>(templates.Count);
        foreach (var template in templates)
        {
            var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
                .Where(field => field.BlockTemplateId == template.Id)
                .OrderBy(field => field.DisplayOrder)
                .ToListAsync(), cancellationToken);
            result.Add(new BlockTemplateDefinition { Template = template, Fields = fields });
        }
        return result;
    }

    internal async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<BlockTemplate>(blockTemplateId), cancellationToken);
        if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return null;
        var fields = await _database.ReadAsync(connection => connection.Table<BlockTemplateField>()
            .Where(field => field.BlockTemplateId == template.Id)
            .OrderBy(field => field.DisplayOrder)
            .ToListAsync(), cancellationToken);
        return new BlockTemplateDefinition { Template = template, Fields = fields };
    }

    internal async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom du modèle de bloc est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName)) throw new ArgumentException("Le nom du bloc est requis.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);
        var now = DateTime.UtcNow;
        var template = new BlockTemplate { Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, Name = name.Trim(), BlockName = blockName.Trim(), CreatedAt = now, UpdatedAt = now };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var sourceField in fields.OrderBy(field => field.DisplayOrder))
                connection.Insert(new BlockTemplateField { Id = Guid.NewGuid(), BlockTemplateId = template.Id, Label = sourceField.Label, FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder, OptionsJson = sourceField.OptionsJson });
        }, cancellationToken);
        return await GetBlockTemplateAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    }

    internal async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        var target = await _getTemplate(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche cible est introuvable.");
        if (target.Template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var source = await GetBlockTemplateAsync(blockTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");
        var block = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = target.Template.Id, Name = source.Template.BlockName, DisplayOrder = 0 };
        var createdFields = new List<FieldDefinition>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>().Where(item => item.TemplateId == target.Template.Id).Count();
            connection.Insert(block);
            foreach (var sourceField in source.Fields.OrderBy(field => field.DisplayOrder))
            {
                var field = new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = block.Id, Label = sourceField.Label, FieldType = sourceField.FieldType, DisplayOrder = sourceField.DisplayOrder, OptionsJson = sourceField.OptionsJson };
                connection.Insert(field);
                createdFields.Add(field);
            }
            TouchTemplate(connection, target.Template.Id);
        }, cancellationToken);
        return new BlockDefinitionModel { Block = block, Fields = createdFields };
    }

}

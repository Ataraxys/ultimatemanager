using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Persists dynamic records and their field values. It shares the application's
/// SQLite coordinator and workspace context; it never opens its own connection.
/// </summary>
public sealed class SqliteDynamicFormRecordService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitialized;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _loadTemplate;

    public SqliteDynamicFormRecordService(
    ISqliteDatabase database,
    IWorkspaceContext workspaceContext,
    Func<CancellationToken, Task> ensureInitialized,
    Func<Guid, CancellationToken, Task<TemplateDefinition?>> loadTemplate)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitialized = ensureInitialized;
        _loadTemplate = loadTemplate;
        }

        private Task<TemplateDefinition?> LoadTemplateByIdAsync(Guid templateId, CancellationToken cancellationToken) =>
        _loadTemplate(templateId, cancellationToken);

        public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(
        Guid externalEntityId,
        CancellationToken cancellationToken = default)
        {
            await _ensureInitialized(cancellationToken);
            var record = await _database.ReadAsync(connection => connection.Table<EntityRecord>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId &&
            item.ExternalEntityId == externalEntityId)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync(), cancellationToken);
            return record is null ? null : await GetRecordAsync(record.Id, cancellationToken);
            }

            public async Task SaveFieldValueAsync(
            Guid recordId,
            Guid fieldDefinitionId,
            string valueJson,
            CancellationToken cancellationToken = default)
            {
                await SaveFieldValuesAsync(recordId, new Dictionary<Guid, string> { [fieldDefinitionId] = valueJson }, cancellationToken);
                }

                public async Task SaveFieldValuesAsync(
                Guid recordId,
                IReadOnlyDictionary<Guid, string> values,
                CancellationToken cancellationToken = default)
                {
                    await _ensureInitialized(cancellationToken);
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
                                    if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId || template.Id != record.TemplateId)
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
                                                        });
                                                        }

                                                        public async Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default)
                                                        {
                                                            var template = await LoadTemplateByIdAsync(templateId, cancellationToken)
                                                            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
                                                            var now = DateTime.UtcNow;
                                                            var record = new EntityRecord
                                                            {
                                                                Id = Guid.NewGuid(),
                                                                WorkspaceId = _workspaceContext.WorkspaceId,
                                                                TemplateId = template.Template.Id,
                                                                EntityType = template.Template.EntityType,
                                                                CreatedAt = now,
                                                                UpdatedAt = now
                                                                };
                                                                var blocks = new List<BlockInstanceModel>(template.Blocks.Count);
                                                                foreach (var blockDefinition in template.Blocks)
                                                                {
                                                                    var block = new BlockInstance
                                                                    {
                                                                        Id = Guid.NewGuid(),
                                                                        EntityRecordId = record.Id,
                                                                        BlockDefinitionId = blockDefinition.Block.Id,
                                                                        Name = blockDefinition.Block.Name,
                                                                        DisplayOrder = blockDefinition.Block.DisplayOrder
                                                                        };
                                                                        blocks.Add(new BlockInstanceModel { Block = block, Values = [] });
                                                                        }

                                                                        await _database.ExecuteTransactionAsync(connection =>
                                                                        {
                                                                            connection.Insert(record);
                                                                            foreach (var block in blocks)
                                                                            {
                                                                                connection.Insert(block.Block);
                                                                                }
                                                                                }, cancellationToken);

                                                                                return new EntityRecordModel { Record = record, Blocks = blocks };
                                                                                }

                                                                                public async Task<EntityRecordModel> GetOrCreateRecordAsync(
                                                                                Guid externalEntityId,
                                                                                Guid templateId,
                                                                                CancellationToken cancellationToken = default)
                                                                                {
                                                                                    await _ensureInitialized(cancellationToken);
                                                                                    var recordId = Guid.Empty;
                                                                                    await _database.ExecuteTransactionAsync(connection =>
                                                                                    {
                                                                                        var existing = connection.Table<EntityRecord>()
                                                                                        .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ExternalEntityId == externalEntityId)
                                                                                        .OrderByDescending(item => item.UpdatedAt)
                                                                                        .FirstOrDefault();
                                                                                        if (existing is not null)
                                                                                        {
                                                                                            if (existing.TemplateId != templateId)
                                                                                            {
                                                                                                throw new InvalidOperationException(
                                                                                                "Cette fiche possède déjà des données associées à un autre modèle. " +
                                                                                                "Le changement de modèle est bloqué tant qu'une migration qui conserve ces données n'est pas disponible.");
                                                                                                }

                                                                                                recordId = existing.Id;
                                                                                                return;
                                                                                                }

                                                                                                var template = connection.Find<EntityTemplate>(templateId);
                                                                                                if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                                                                                                {
                                                                                                    throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
                                                                                                    }

                                                                                                    var now = DateTime.UtcNow;
                                                                                                    var record = new EntityRecord
                                                                                                    {
                                                                                                        Id = Guid.NewGuid(),
                                                                                                        WorkspaceId = _workspaceContext.WorkspaceId,
                                                                                                        TemplateId = templateId,
                                                                                                        ExternalEntityId = externalEntityId,
                                                                                                        EntityType = template.EntityType,
                                                                                                        CreatedAt = now,
                                                                                                        UpdatedAt = now
                                                                                                        };
                                                                                                        recordId = record.Id;
                                                                                                        connection.Insert(record);
                                                                                                        foreach (var definition in connection.Table<BlockDefinition>()
                                                                                                        .Where(item => item.TemplateId == templateId)
                                                                                                        .OrderBy(item => item.DisplayOrder)
                                                                                                        .ToList())
                                                                                                        {
                                                                                                            connection.Insert(new BlockInstance
                                                                                                            {
                                                                                                                Id = Guid.NewGuid(),
                                                                                                                EntityRecordId = record.Id,
                                                                                                                BlockDefinitionId = definition.Id,
                                                                                                                Name = definition.Name,
                                                                                                                DisplayOrder = definition.DisplayOrder
                                                                                                                });
                                                                                                                }
                                                                                                                }, cancellationToken);

                                                                                                                return await GetRecordAsync(recordId == Guid.Empty
                                                                                                                ? throw new InvalidOperationException("La création de la fiche a échoué.")
                                                                                                                : recordId,
                                                                                                                cancellationToken)
                                                                                                                ?? throw new InvalidOperationException("La fiche dynamique existante est inaccessible.");
                                                                                                                }

                                                                                                                private async Task EnsureBlockInstancesAsync(EntityRecord record)
                                                                                                                {
                                                                                                                    await _database.ExecuteTransactionAsync(connection =>
                                                                                                                    {
                                                                                                                        var definitions = connection.Table<BlockDefinition>()
                                                                                                                        .Where(definition => definition.TemplateId == record.TemplateId)
                                                                                                                        .OrderBy(definition => definition.DisplayOrder)
                                                                                                                        .ToList();
                                                                                                                        var existingIds = connection.Table<BlockInstance>()
                                                                                                                        .Where(block => block.EntityRecordId == record.Id)
                                                                                                                        .ToList()
                                                                                                                        .Select(block => block.BlockDefinitionId)
                                                                                                                        .ToHashSet();
                                                                                                                        foreach (var definition in definitions.Where(definition => !existingIds.Contains(definition.Id)))
                                                                                                                        {
                                                                                                                            connection.Insert(new BlockInstance
                                                                                                                            {
                                                                                                                                Id = Guid.NewGuid(),
                                                                                                                                EntityRecordId = record.Id,
                                                                                                                                BlockDefinitionId = definition.Id,
                                                                                                                                Name = definition.Name,
                                                                                                                                DisplayOrder = definition.DisplayOrder
                                                                                                                                });
                                                                                                                                }
                                                                                                                                });
                                                                                                                                }

                                                                                                                                public async Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
                                                                                                                                {
                                                                                                                                    await _ensureInitialized(cancellationToken);
                                                                                                                                    var record = await _database.ReadAsync(connection => connection.FindAsync<EntityRecord>(recordId), cancellationToken);
                                                                                                                                    if (record is null || record.WorkspaceId != _workspaceContext.WorkspaceId)
                                                                                                                                    {
                                                                                                                                        return null;
                                                                                                                                        }

                                                                                                                                        await EnsureBlockInstancesAsync(record);
                                                                                                                                        return await _database.ReadAsync(async connection =>
                                                                                                                                        {
                                                                                                                                            var currentRecord = await connection.FindAsync<EntityRecord>(recordId);
                                                                                                                                            if (currentRecord is null || currentRecord.WorkspaceId != _workspaceContext.WorkspaceId)
                                                                                                                                            {
                                                                                                                                                return null;
                                                                                                                                                }

                                                                                                                                                var allBlocks = await connection.Table<BlockInstance>()
                                                                                                                                                .Where(block => block.EntityRecordId == recordId)
                                                                                                                                                .OrderBy(block => block.DisplayOrder)
                                                                                                                                                .ToListAsync();
                                                                                                                                                var definitions = await connection.Table<BlockDefinition>()
                                                                                                                                                .Where(definition => definition.TemplateId == currentRecord.TemplateId)
                                                                                                                                                .ToListAsync();
                                                                                                                                                var definitionIds = definitions.Select(definition => definition.Id).ToHashSet();
                                                                                                                                                var blocks = allBlocks
                                                                                                                                                .Where(block => definitionIds.Contains(block.BlockDefinitionId))
                                                                                                                                                .GroupBy(block => block.BlockDefinitionId)
                                                                                                                                                .Select(group => group.OrderBy(block => block.Id).First())
                                                                                                                                                .OrderBy(block => block.DisplayOrder)
                                                                                                                                                .ToList();
                                                                                                                                                var values = await connection.Table<FieldValue>()
                                                                                                                                                .Where(value => value.EntityRecordId == recordId)
                                                                                                                                                .ToListAsync();
                                                                                                                                                var models = new List<BlockInstanceModel>(blocks.Count);
                                                                                                                                                foreach (var block in blocks)
                                                                                                                                                {
                                                                                                                                                    var fieldDefinitions = await connection.Table<FieldDefinition>()
                                                                                                                                                    .Where(field => field.BlockDefinitionId == block.BlockDefinitionId)
                                                                                                                                                    .ToListAsync();
                                                                                                                                                    var fieldIds = fieldDefinitions.Select(field => field.Id).ToHashSet();
                                                                                                                                                    models.Add(new BlockInstanceModel
                                                                                                                                                    {
                                                                                                                                                        Block = block,
                                                                                                                                                        Values = values.Where(value => fieldIds.Contains(value.FieldDefinitionId)).ToList()
                                                                                                                                                        });
                                                                                                                                                        }

                                                                                                                                                        return new EntityRecordModel { Record = currentRecord, Blocks = models };
                                                                                                                                                        }, cancellationToken);
                                                                                                                                                        }
                                                                                                                                                    }

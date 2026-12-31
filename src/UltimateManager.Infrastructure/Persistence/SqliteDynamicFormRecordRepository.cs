using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// SQLite adapter for dynamic-form records. All persistence rows and workspace guards
/// remain in Infrastructure; returned data is expressed through Application read models.
/// </summary>
public sealed class SqliteDynamicFormRecordRepository : IDynamicFormRecordRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;

    public SqliteDynamicFormRecordRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
    }

    public async Task<DynamicFormRecord?> GetRecordForExternalEntityAsync(
        Guid externalEntityId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var records = await _database.ReadAsync(connection => connection.Table<EntityRecordRow>()
            .Where(item => item.WorkspaceId == workspaceId && item.ExternalEntityId == externalEntityId)
            .OrderByDescending(item => item.UpdatedAt)
            .ToListAsync(), cancellationToken);
        if (records.Select(item => item.EntityType).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any())
            throw new InvalidOperationException(
                "Plusieurs types d'entités partagent cet identifiant. Le type d'entité doit être précisé.");
        return records.Count == 0 ? null : await GetRecordAsync(records[0].Id, cancellationToken);
    }

    public async Task<DynamicFormRecord?> GetRecordForExternalEntityAsync(
        Guid externalEntityId,
        string entityType,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var record = await _database.ReadAsync(connection => connection.Table<EntityRecordRow>()
            .Where(item => item.WorkspaceId == workspaceId &&
                item.ExternalEntityId == externalEntityId &&
                item.EntityType == entityType)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync(), cancellationToken);
        return record is null ? null : await GetRecordAsync(record.Id, cancellationToken);
    }

    public async Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(values);
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (values.Count == 0)
            return;

        var workspaceId = _workspaceContext.WorkspaceId;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var record = connection.Find<EntityRecordRow>(recordId);
            if (record is null || record.WorkspaceId != workspaceId)
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");

            var template = connection.Find<EntityTemplateRow>(record.TemplateId);
            EnsureTemplate(template, workspaceId);
            if (!string.Equals(template!.EntityType, record.EntityType, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Le type d’entité de la fiche ne correspond pas au type du modèle associé.");

            // Resolve and validate all field definitions in one pass. The previous
            // implementation performed several SQLite lookups for every mapped field.
            var fieldIds = values.Keys.ToHashSet();
            var fields = connection.Table<FieldDefinitionRow>()
                .Where(field => field.TemplateId == record.TemplateId)
                .ToList()
                .Where(field => fieldIds.Contains(field.Id))
                .ToDictionary(field => field.Id);
            if (fields.Count != fieldIds.Count)
                throw new InvalidOperationException("La fiche ou le champ demandé n’existe pas dans cet espace de travail.");

            var blockIds = fields.Values
                .Where(field => field.BlockDefinitionId.HasValue)
                .Select(field => field.BlockDefinitionId!.Value)
                .Distinct()
                .ToHashSet();
            if (blockIds.Count > 0)
            {
                var validBlockIds = connection.Table<BlockDefinitionRow>()
                    .Where(block => block.TemplateId == record.TemplateId)
                    .ToList()
                    .Where(block => blockIds.Contains(block.Id))
                    .Select(block => block.Id)
                    .ToHashSet();
                if (validBlockIds.Count != blockIds.Count)
                    throw new InvalidOperationException("Le champ référence un bloc absent ou appartenant à un autre modèle.");
            }

            var existingValues = connection.Table<FieldValueRow>()
                .Where(item => item.EntityRecordId == recordId)
                .ToList()
                .Where(item => fieldIds.Contains(item.FieldDefinitionId))
                .ToDictionary(item => item.FieldDefinitionId);
            var now = DateTime.UtcNow;
            foreach (var (fieldDefinitionId, valueJson) in values)
            {
                if (existingValues.TryGetValue(fieldDefinitionId, out var value))
                {
                    var updated = connection.Execute(
                        "UPDATE FieldValues SET ValueJson = ?, UpdatedAt = ? WHERE Id = ? AND EntityRecordId = ? AND FieldDefinitionId = ?",
                        valueJson, now, value.Id, recordId, fieldDefinitionId);
                    if (updated != 1)
                        throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                }
                else
                {
                    connection.Insert(new FieldValueRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = now
                    });
                }
            }

            record.UpdatedAt = now;
            connection.Update(record);
        }, cancellationToken);
    }

    public async Task<DynamicFormRecord> CreateRecordAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var template = await _templateCatalog.GetByIdAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        var workspaceId = _workspaceContext.WorkspaceId;
        var now = DateTime.UtcNow;
        var record = new EntityRecordRow
        {
            Id = Guid.NewGuid(),
            WorkspaceId = workspaceId,
            TemplateId = template.Id,
            EntityType = template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var blocks = template.Blocks.Select(block => new BlockInstanceRow
        {
            Id = Guid.NewGuid(),
            EntityRecordId = record.Id,
            BlockDefinitionId = block.Id,
            Name = block.Name,
            DisplayOrder = block.DisplayOrder
        }).ToArray();

        await _database.ExecuteTransactionAsync(connection =>
        {
            var currentTemplate = connection.Find<EntityTemplateRow>(templateId);
            EnsureTemplate(currentTemplate, workspaceId);
            connection.Insert(record);
            foreach (var block in blocks)
                connection.Insert(block);
        }, cancellationToken);

        return new DynamicFormRecord(record.Id, record.WorkspaceId, record.TemplateId,
            record.ExternalEntityId, record.EntityType, record.CreatedAt, record.UpdatedAt,
            blocks.Select(ToApplicationBlock).ToArray());
    }

    public async Task<DynamicFormRecord> GetOrCreateRecordAsync(
        Guid externalEntityId,
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var recordId = Guid.Empty;

        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplateRow>(templateId);
            EnsureTemplate(template, workspaceId);
            var existing = connection.Table<EntityRecordRow>()
                .Where(item => item.WorkspaceId == workspaceId &&
                    item.ExternalEntityId == externalEntityId &&
                    item.EntityType == template!.EntityType)
                .OrderByDescending(item => item.UpdatedAt)
                .FirstOrDefault();
            if (existing is not null)
            {
                if (existing.TemplateId != templateId)
                    throw new InvalidOperationException(
                        "Cette fiche possède déjà des données associées à un autre modèle. " +
                        "Le changement de modèle est bloqué tant qu'une migration qui conserve ces données n'est pas disponible.");
                recordId = existing.Id;
                return;
            }
            var now = DateTime.UtcNow;
            var record = new EntityRecordRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                TemplateId = templateId,
                ExternalEntityId = externalEntityId,
                EntityType = template!.EntityType,
                CreatedAt = now,
                UpdatedAt = now
            };
            recordId = record.Id;
            connection.Insert(record);

            foreach (var definition in connection.Table<BlockDefinitionRow>()
                .Where(item => item.TemplateId == templateId)
                .OrderBy(item => item.DisplayOrder)
                .ToList())
            {
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = definition.Id,
                    Name = definition.Name,
                    DisplayOrder = definition.DisplayOrder
                });
            }
        }, cancellationToken);

        if (recordId == Guid.Empty)
            throw new InvalidOperationException("La création de la fiche a échoué.");

        return await GetRecordAsync(recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche dynamique existante est inaccessible.");
    }

    public async Task<DynamicFormRecord?> GetRecordAsync(
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        var record = await _database.ReadAsync(
            connection => connection.FindAsync<EntityRecordRow>(recordId), cancellationToken);
        if (record is null || record.WorkspaceId != workspaceId)
            return null;

        await EnsureBlockInstancesAsync(record, workspaceId, cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var currentRecord = await connection.FindAsync<EntityRecordRow>(recordId);
            if (currentRecord is null || currentRecord.WorkspaceId != workspaceId)
                return null;

            var allBlocks = await connection.Table<BlockInstanceRow>()
                .Where(block => block.EntityRecordId == recordId)
                .OrderBy(block => block.DisplayOrder)
                .ToListAsync();
            var definitions = await connection.Table<BlockDefinitionRow>()
                .Where(definition => definition.TemplateId == currentRecord.TemplateId)
                .ToListAsync();
            var definitionIds = definitions.Select(definition => definition.Id).ToHashSet();
            var blocks = allBlocks
                .Where(block => definitionIds.Contains(block.BlockDefinitionId))
                .GroupBy(block => block.BlockDefinitionId)
                .Select(group => group.OrderBy(block => block.Id).First())
                .OrderBy(block => block.DisplayOrder)
                .ToList();
            // Load all field definitions and values once. The previous implementation
            // queried field definitions once per block and repeatedly scanned all values,
            // multiplying SQLite round-trips and CPU work for large templates.
            var fieldDefinitions = await connection.Table<FieldDefinitionRow>()
                .Where(field => field.TemplateId == currentRecord.TemplateId)
                .OrderBy(field => field.DisplayOrder)
                .ToListAsync();
            var values = await connection.Table<FieldValueRow>()
                .Where(value => value.EntityRecordId == recordId)
                .ToListAsync();
            var valuesByFieldId = values
                .GroupBy(value => value.FieldDefinitionId)
                .ToDictionary(group => group.Key, group => group.First());
            var fieldsByBlockId = fieldDefinitions
                .Where(field => field.BlockDefinitionId != null)
                .GroupBy(field => field.BlockDefinitionId!.Value)
                .ToDictionary(group => group.Key, group => group.Select(field => field.Id).ToArray());

            var resultBlocks = new List<DynamicFormRecordBlock>(blocks.Count);
            foreach (var block in blocks)
            {
                fieldsByBlockId.TryGetValue(block.BlockDefinitionId, out var fieldIds);
                resultBlocks.Add(new DynamicFormRecordBlock(
                    block.Id,
                    block.BlockDefinitionId,
                    block.Name,
                    block.DisplayOrder,
                    fieldIds is null
                        ? []
                        : fieldIds
                            .Where(valuesByFieldId.ContainsKey)
                            .Select(fieldId => ToApplicationValue(valuesByFieldId[fieldId]))
                            .ToArray()));
            }

            var resultStandaloneFields = fieldDefinitions
                .Where(field => field.BlockDefinitionId == null)
                .Select(field =>
                {
                    valuesByFieldId.TryGetValue(field.Id, out var fieldValue);
                    return new DynamicFormRecordStandaloneField(
                        new DynamicFormTemplateField(field.Id, field.Label,
                            (UltimateManager.Domain.Enums.FieldType)field.FieldType,
                            field.DisplayOrder, field.OptionsJson),
                        fieldValue is null ? null : ToApplicationValue(fieldValue));
                }).ToArray();

            return new DynamicFormRecord(
                currentRecord.Id, currentRecord.WorkspaceId, currentRecord.TemplateId,
                currentRecord.ExternalEntityId, currentRecord.EntityType,
                currentRecord.CreatedAt, currentRecord.UpdatedAt, resultBlocks, resultStandaloneFields);
        }, cancellationToken);
    }

    public async Task<IReadOnlyList<DynamicFormRecord>> GetRecordsAsync(
        IReadOnlyCollection<Guid> recordIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(recordIds);
        var ids = recordIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (ids.Length == 0)
            return [];

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;

        // Repair legacy/missing block instances in one transaction for the whole
        // requested set, instead of opening one transaction per record.
        await _database.ExecuteTransactionAsync(connection =>
        {
            var records = new List<EntityRecordRow>();
            foreach (var batch in ids.Chunk(500))
            {
                var batchIds = batch.ToArray();
                records.AddRange(connection.Table<EntityRecordRow>()
                    .Where(record => record.WorkspaceId == workspaceId && batchIds.Contains(record.Id))
                    .ToList());
            }

            var templateIds = records.Select(record => record.TemplateId).Distinct().ToArray();
            var templates = new Dictionary<Guid, EntityTemplateRow>();
            foreach (var batch in templateIds.Chunk(500))
            {
                var batchIds = batch.ToArray();
                foreach (var template in connection.Table<EntityTemplateRow>()
                    .Where(item => item.WorkspaceId == workspaceId && batchIds.Contains(item.Id)).ToList())
                    templates[template.Id] = template;
            }

            foreach (var record in records)
            {
                if (!templates.TryGetValue(record.TemplateId, out var template) ||
                    !string.Equals(template.EntityType, record.EntityType, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("La fiche dynamique référence un modèle absent ou incompatible.");
            }

            var definitionsByTemplate = new Dictionary<Guid, BlockDefinitionRow[]>();
            foreach (var batch in templateIds.Chunk(500))
            {
                var batchIds = batch.ToArray();
                var definitions = connection.Table<BlockDefinitionRow>()
                    .Where(definition => batchIds.Contains(definition.TemplateId))
                    .OrderBy(definition => definition.DisplayOrder)
                    .ToList();
                foreach (var group in definitions.GroupBy(definition => definition.TemplateId))
                    definitionsByTemplate[group.Key] = group.ToArray();
            }

            var existingByRecord = new Dictionary<Guid, HashSet<Guid>>();
            foreach (var batch in records.Select(record => record.Id).Chunk(500))
            {
                var batchIds = batch.ToArray();
                foreach (var block in connection.Table<BlockInstanceRow>()
                    .Where(item => batchIds.Contains(item.EntityRecordId)).ToList())
                {
                    if (!existingByRecord.TryGetValue(block.EntityRecordId, out var idsForRecord))
                        existingByRecord[block.EntityRecordId] = idsForRecord = [];
                    idsForRecord.Add(block.BlockDefinitionId);
                }
            }

            foreach (var record in records)
            {
                var existingIds = existingByRecord.GetValueOrDefault(record.Id) ?? [];
                foreach (var definition in definitionsByTemplate.GetValueOrDefault(record.TemplateId) ?? [])
                {
                    if (!existingIds.Add(definition.Id))
                        continue;
                    connection.Insert(new BlockInstanceRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = definition.Id,
                        Name = definition.Name,
                        DisplayOrder = definition.DisplayOrder
                    });
                }
            }
        }, cancellationToken);

        return await _database.ReadAsync(async connection =>
        {
            var records = new List<EntityRecordRow>();
            foreach (var batch in ids.Chunk(500))
            {
                var batchIds = batch.ToArray();
                records.AddRange(await connection.Table<EntityRecordRow>()
                    .Where(record => record.WorkspaceId == workspaceId && batchIds.Contains(record.Id))
                    .ToListAsync());
            }
            if (records.Count == 0)
                return (IReadOnlyList<DynamicFormRecord>)[];

            var recordIdsFound = records.Select(record => record.Id).ToHashSet();
            var templateIds = records.Select(record => record.TemplateId).Distinct().ToArray();
            var blocks = new List<BlockInstanceRow>();
            foreach (var batch in recordIdsFound.Chunk(500))
            {
                var batchIds = batch.ToArray();
                blocks.AddRange(await connection.Table<BlockInstanceRow>()
                    .Where(block => batchIds.Contains(block.EntityRecordId))
                    .OrderBy(block => block.DisplayOrder)
                    .ToListAsync());
            }

            var definitions = new List<BlockDefinitionRow>();
            var fieldDefinitions = new List<FieldDefinitionRow>();
            foreach (var batch in templateIds.Chunk(500))
            {
                var batchIds = batch.ToArray();
                definitions.AddRange(await connection.Table<BlockDefinitionRow>()
                    .Where(item => batchIds.Contains(item.TemplateId)).ToListAsync());
                fieldDefinitions.AddRange(await connection.Table<FieldDefinitionRow>()
                    .Where(item => batchIds.Contains(item.TemplateId))
                    .OrderBy(item => item.DisplayOrder).ToListAsync());
            }

            var values = new List<FieldValueRow>();
            foreach (var batch in recordIdsFound.Chunk(500))
            {
                var batchIds = batch.ToArray();
                values.AddRange(await connection.Table<FieldValueRow>()
                    .Where(item => batchIds.Contains(item.EntityRecordId)).ToListAsync());
            }

            var definitionsByTemplate = definitions.GroupBy(item => item.TemplateId)
                .ToDictionary(group => group.Key, group => group.Select(item => item.Id).ToHashSet());
            var fieldsByTemplate = fieldDefinitions.GroupBy(item => item.TemplateId)
                .ToDictionary(group => group.Key, group => group.ToArray());
            var blocksByRecord = blocks.GroupBy(item => item.EntityRecordId)
                .ToDictionary(group => group.Key, group => group.ToArray());
            var valuesByRecord = values.GroupBy(item => item.EntityRecordId)
                .ToDictionary(group => group.Key, group => group.GroupBy(value => value.FieldDefinitionId)
                    .ToDictionary(valueGroup => valueGroup.Key, valueGroup => valueGroup.First()));

            var result = new List<DynamicFormRecord>(records.Count);
            foreach (var record in records)
            {
                var validDefinitionIds = definitionsByTemplate.GetValueOrDefault(record.TemplateId) ?? [];
                var recordBlocks = blocksByRecord.GetValueOrDefault(record.Id) ?? [];
                var recordValues = valuesByRecord.GetValueOrDefault(record.Id) ?? [];
                var fields = fieldsByTemplate.GetValueOrDefault(record.TemplateId) ?? [];
                var resultBlocks = recordBlocks
                    .Where(block => validDefinitionIds.Contains(block.BlockDefinitionId))
                    .GroupBy(block => block.BlockDefinitionId)
                    .Select(group => group.OrderBy(block => block.Id).First())
                    .OrderBy(block => block.DisplayOrder)
                    .Select(block =>
                    {
                        var fieldIds = fields.Where(field => field.BlockDefinitionId == block.BlockDefinitionId)
                            .Select(field => field.Id);
                        return new DynamicFormRecordBlock(block.Id, block.BlockDefinitionId, block.Name,
                            block.DisplayOrder, fieldIds.Where(recordValues.ContainsKey)
                                .Select(fieldId => ToApplicationValue(recordValues[fieldId])).ToArray());
                    }).ToArray();

                var standalone = fields.Where(field => field.BlockDefinitionId == null)
                    .Select(field =>
                    {
                        recordValues.TryGetValue(field.Id, out var value);
                        return new DynamicFormRecordStandaloneField(
                            new DynamicFormTemplateField(field.Id, field.Label,
                                (UltimateManager.Domain.Enums.FieldType)field.FieldType,
                                field.DisplayOrder, field.OptionsJson),
                            value is null ? null : ToApplicationValue(value));
                    }).ToArray();

                result.Add(new DynamicFormRecord(record.Id, record.WorkspaceId, record.TemplateId,
                    record.ExternalEntityId, record.EntityType, record.CreatedAt, record.UpdatedAt,
                    resultBlocks, standalone));
            }

            return (IReadOnlyList<DynamicFormRecord>)result;
        }, cancellationToken);
    }

    private async Task EnsureBlockInstancesAsync(
        EntityRecordRow record,
        Guid workspaceId,
        CancellationToken cancellationToken)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var currentRecord = connection.Find<EntityRecordRow>(record.Id);
            if (currentRecord is null || currentRecord.WorkspaceId != workspaceId)
                throw new InvalidOperationException("La fiche demandée n’existe pas dans cet espace de travail.");
            var template = connection.Find<EntityTemplateRow>(currentRecord.TemplateId);
            EnsureTemplate(template, workspaceId);
            if (!string.Equals(template!.EntityType, currentRecord.EntityType, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Le type d’entité de la fiche ne correspond pas au type du modèle associé.");

            var definitions = connection.Table<BlockDefinitionRow>()
                .Where(definition => definition.TemplateId == currentRecord.TemplateId)
                .OrderBy(definition => definition.DisplayOrder)
                .ToList();
            var existingIds = connection.Table<BlockInstanceRow>()
                .Where(block => block.EntityRecordId == currentRecord.Id)
                .ToList()
                .Select(block => block.BlockDefinitionId)
                .ToHashSet();
            foreach (var definition in definitions.Where(definition => !existingIds.Contains(definition.Id)))
            {
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = currentRecord.Id,
                    BlockDefinitionId = definition.Id,
                    Name = definition.Name,
                    DisplayOrder = definition.DisplayOrder
                });
            }
        }, cancellationToken);
    }

    private static void EnsureTemplate(EntityTemplateRow? template, Guid workspaceId)
    {
        if (template is null || template.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
    }

    private static DynamicFormRecordBlock ToApplicationBlock(BlockInstanceRow block) =>
        new(block.Id, block.BlockDefinitionId, block.Name, block.DisplayOrder, []);

    private static DynamicFormRecordFieldValue ToApplicationValue(FieldValueRow value) =>
        new(value.Id, value.FieldDefinitionId, value.ValueJson, value.UpdatedAt);
}

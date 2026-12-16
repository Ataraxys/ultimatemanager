using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns creation, retrieval and block-instance reconciliation for dynamic records.
/// The public dynamic-form service remains the application-facing facade.
/// </summary>
internal sealed class SqliteDynamicRecordService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitializedAsync;
    private readonly Func<Guid, CancellationToken, Task<TemplateDefinition?>> _getTemplateAsync;

    internal SqliteDynamicRecordService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitializedAsync,
        Func<Guid, CancellationToken, Task<TemplateDefinition?>> getTemplateAsync)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitializedAsync = ensureInitializedAsync;
        _getTemplateAsync = getTemplateAsync;
    }

    internal async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default)
    {
        await _ensureInitializedAsync(cancellationToken);
        var record = await _database.ReadAsync(connection => connection.Table<EntityRecord>()
            .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ExternalEntityId == externalEntityId)
            .OrderByDescending(item => item.UpdatedAt)
            .FirstOrDefaultAsync(), cancellationToken);
        return record is null ? null : await GetRecordAsync(record.Id, cancellationToken);
    }

    internal async Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        var template = await _getTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");
        var now = DateTime.UtcNow;
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, TemplateId = template.Template.Id,
            EntityType = template.Template.EntityType, CreatedAt = now, UpdatedAt = now
        };
        var blocks = new List<BlockInstanceModel>(template.Blocks.Count);
        foreach (var blockDefinition in template.Blocks)
        {
            var block = new BlockInstance
            {
                Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = blockDefinition.Block.Id,
                Name = blockDefinition.Block.Name, DisplayOrder = blockDefinition.Block.DisplayOrder
            };
            blocks.Add(new BlockInstanceModel { Block = block, Values = [] });
        }

        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(record);
            foreach (var block in blocks) connection.Insert(block.Block);
        }, cancellationToken);
        return new EntityRecordModel { Record = record, Blocks = blocks };
    }

    internal async Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default)
    {
        await _ensureInitializedAsync(cancellationToken);
        var recordId = Guid.Empty;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Table<EntityRecord>()
                .Where(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.ExternalEntityId == externalEntityId)
                .OrderByDescending(item => item.UpdatedAt).FirstOrDefault();
            if (existing is not null)
            {
                if (existing.TemplateId != templateId)
                    throw new InvalidOperationException("Cette fiche possède déjà des données associées à un autre modèle. " +
                        "Le changement de modèle est bloqué tant qu'une migration qui conserve ces données n'est pas disponible.");
                recordId = existing.Id;
                return;
            }

            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le modèle demandé n’existe pas dans cet espace de travail.");

            var now = DateTime.UtcNow;
            var record = new EntityRecord
            {
                Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId, TemplateId = templateId,
                ExternalEntityId = externalEntityId, EntityType = template.EntityType, CreatedAt = now, UpdatedAt = now
            };
            recordId = record.Id;
            connection.Insert(record);
            foreach (var definition in connection.Table<BlockDefinition>().Where(item => item.TemplateId == templateId)
                         .OrderBy(item => item.DisplayOrder).ToList())
            {
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = definition.Id,
                    Name = definition.Name, DisplayOrder = definition.DisplayOrder
                });
            }
        }, cancellationToken);

        return await GetRecordAsync(recordId == Guid.Empty
                ? throw new InvalidOperationException("La création de la fiche a échoué.") : recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche dynamique existante est inaccessible.");
    }

    internal async Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        await _ensureInitializedAsync(cancellationToken);
        var recordContext = await _database.ReadAsync(async connection =>
        {
            var currentRecord = await connection.FindAsync<EntityRecord>(recordId);
            if (currentRecord is null)
                return (Record: (EntityRecord?)null, Template: (EntityTemplate?)null);

            var template = await connection.FindAsync<EntityTemplate>(currentRecord.TemplateId);
            return (Record: currentRecord, Template: template);
        }, cancellationToken);
        var record = recordContext.Record;
        if (record is null ||
            record.WorkspaceId != _workspaceContext.WorkspaceId ||
            recordContext.Template is null ||
            recordContext.Template.WorkspaceId != _workspaceContext.WorkspaceId)
            return null;

        await EnsureBlockInstancesAsync(record, cancellationToken);
        return await _database.ReadAsync(async connection =>
        {
            var currentRecord = await connection.FindAsync<EntityRecord>(recordId);
            if (currentRecord is null || currentRecord.WorkspaceId != _workspaceContext.WorkspaceId) return null;
            var currentTemplate = await connection.FindAsync<EntityTemplate>(currentRecord.TemplateId);
            if (currentTemplate is null || currentTemplate.WorkspaceId != _workspaceContext.WorkspaceId) return null;

            var allBlocks = await connection.Table<BlockInstance>().Where(block => block.EntityRecordId == recordId)
                .OrderBy(block => block.DisplayOrder).ToListAsync();
            var definitions = await connection.Table<BlockDefinition>().Where(definition => definition.TemplateId == currentRecord.TemplateId).ToListAsync();
            var definitionIds = definitions.Select(definition => definition.Id).ToHashSet();
            var blocks = allBlocks.Where(block => definitionIds.Contains(block.BlockDefinitionId))
                .GroupBy(block => block.BlockDefinitionId).Select(group => group.OrderBy(block => block.Id).First())
                .OrderBy(block => block.DisplayOrder).ToList();
            var values = await connection.Table<FieldValue>().Where(value => value.EntityRecordId == recordId).ToListAsync();
            var models = new List<BlockInstanceModel>(blocks.Count);
            foreach (var block in blocks)
            {
                var fieldDefinitions = await connection.Table<FieldDefinition>().Where(field => field.BlockDefinitionId == block.BlockDefinitionId).ToListAsync();
                var fieldIds = fieldDefinitions.Select(field => field.Id).ToHashSet();
                models.Add(new BlockInstanceModel { Block = block, Values = values.Where(value => fieldIds.Contains(value.FieldDefinitionId)).ToList() });
            }
            return new EntityRecordModel { Record = currentRecord, Blocks = models };
        }, cancellationToken);
    }

    private async Task EnsureBlockInstancesAsync(EntityRecord record, CancellationToken cancellationToken)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(record.TemplateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return;

            var definitions = connection.Table<BlockDefinition>().Where(definition => definition.TemplateId == record.TemplateId)
                .OrderBy(definition => definition.DisplayOrder).ToList();
            var existingIds = connection.Table<BlockInstance>().Where(block => block.EntityRecordId == record.Id)
                .ToList().Select(block => block.BlockDefinitionId).ToHashSet();
            foreach (var definition in definitions.Where(definition => !existingIds.Contains(definition.Id)))
            {
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(), EntityRecordId = record.Id, BlockDefinitionId = definition.Id,
                    Name = definition.Name, DisplayOrder = definition.DisplayOrder
                });
            }
        }, cancellationToken);
    }
}

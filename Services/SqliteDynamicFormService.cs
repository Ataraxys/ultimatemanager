using System.Text.Json;
using System.Globalization;
using SQLite;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class SqliteDynamicFormService : IClientDynamicFormService, IAsyncDisposable
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteTemplateReader _templateReader;
    private readonly SqliteDynamicFormInitializer _initializer;
    private readonly SqliteDynamicFormStructureService _structureService;
    private readonly SqliteDynamicFormRecordService _recordService;
    private readonly Task _initializationTask;
    private readonly SqliteClientDynamicFormOperations _clientOperations;

    public SqliteDynamicFormService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _templateReader = new SqliteTemplateReader(database, workspaceContext);
        _initializer = new SqliteDynamicFormInitializer(database, workspaceContext);
        _initializationTask = _initializer.InitializeAsync();
        _structureService = new SqliteDynamicFormStructureService(database, workspaceContext, EnsureInitializedAsync);
        _recordService = new SqliteDynamicFormRecordService(database, workspaceContext, EnsureInitializedAsync, GetTemplateAsync);
        _clientOperations = new SqliteClientDynamicFormOperations(
            database,
            workspaceContext,
            EnsureInitializedAsync,
            _initializer.EnsureClientTableAsync,
            EnsureMeetingsObjectAsync,
            GetTemplateAsync,
            _recordService.GetRecordAsync);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                               (template.IsReusable || template.IsSystem) &&
                               template.OwnerClientId == null)
            .OrderBy(template => template.Name)
            .ToListAsync(), cancellationToken);
        var result = new List<TemplateDefinition>(templates.Count);
        foreach (var template in templates)
        {
            result.Add(await LoadTemplateAsync(template, cancellationToken));
        }

        return result;
    }

    public async Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var template = await _database.ReadAsync(connection => connection.FindAsync<EntityTemplate>(templateId), cancellationToken);
        return template is null || template.WorkspaceId != _workspaceContext.WorkspaceId
            ? null
            : await LoadTemplateAsync(template, cancellationToken);
    }

    public async Task<TemplateDefinition> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        var source = await GetTemplateAsync(sourceTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le template source est introuvable.");
        var clone = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerClientId = null,
            IsReusable = true,
            Name = name.Trim(),
            EntityType = source.Template.EntityType,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(clone);
            foreach (var sourceBlock in source.Blocks)
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = clone.Id,
                    Name = sourceBlock.Block.Name,
                    DisplayOrder = sourceBlock.Block.DisplayOrder
                };
                connection.Insert(block);
                foreach (var sourceField in sourceBlock.Fields)
                {
                    connection.Insert(new FieldDefinition
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = block.Id,
                        Label = sourceField.Label,
                        FieldType = sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson
                    });
                }
            }
        }, cancellationToken);

        return await GetTemplateAsync(clone.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le template cloné est introuvable.");
    }

    

    

    


    public Task<TemplateDefinition> EnsureClientTemplateAsync(Guid externalEntityId, Guid sourceTemplateId, CancellationToken cancellationToken = default) =>
        _clientOperations.EnsureClientTemplateAsync(externalEntityId, sourceTemplateId, cancellationToken);

    public Task<EntityRecordModel> CreateClientWithDraftAsync(Client client, TemplateDefinition draft, IReadOnlyDictionary<Guid, string> fieldValues, CancellationToken cancellationToken = default) =>
        _clientOperations.CreateClientWithDraftAsync(client, draft, fieldValues, cancellationToken);

    public Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default) =>
        _clientOperations.SaveClientTemplateAsync(clientTemplateId, name, cancellationToken);

    public Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _clientOperations.ApplyTemplateToAllClientsAsync(templateId, cancellationToken);

    public Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid> clientIds, CancellationToken cancellationToken = default) =>
        _clientOperations.ApplyTemplateToClientsAsync(templateId, clientIds, cancellationToken);

    public async Task<TemplateDefinition> CreateTemplateAsync(
        string name,
        string entityType = "Client",
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            EntityType = entityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(template), cancellationToken);
        return await LoadTemplateAsync(template, cancellationToken);
    }

    

    public async Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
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
                throw new InvalidOperationException("Un modèle intégré ne peut pas être supprimé.");
            }

            if (connection.Table<EntityRecord>().Any(record => record.TemplateId == templateId))
            {
                throw new InvalidOperationException("Ce modèle est utilisé par une fiche client et ne peut pas être supprimé.");
            }

            DeleteTemplateDefinitions(connection, templateId);
            connection.Delete(template);
        }, cancellationToken);
    }

    public Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) =>
        _structureService.AddBlockAsync(templateId, name, cancellationToken);

    public async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default)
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

    public async Task<BlockTemplateDefinition?> GetBlockTemplateAsync(
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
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

    public async Task<BlockTemplateDefinition> SaveBlockTemplateAsync(
        string name,
        string blockName,
        IReadOnlyList<FieldDefinition> fields,
        CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom du modèle de bloc est requis.", nameof(name));
        if (string.IsNullOrWhiteSpace(blockName)) throw new ArgumentException("Le nom du bloc est requis.", nameof(blockName));
        ArgumentNullException.ThrowIfNull(fields);

        var now = DateTime.UtcNow;
        var template = new BlockTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            Name = name.Trim(),
            BlockName = blockName.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(template);
            foreach (var sourceField in fields.OrderBy(field => field.DisplayOrder))
            {
                connection.Insert(new BlockTemplateField
                {
                    Id = Guid.NewGuid(),
                    BlockTemplateId = template.Id,
                    Label = sourceField.Label,
                    FieldType = sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    OptionsJson = sourceField.OptionsJson
                });
            }
        }, cancellationToken);

        return await GetBlockTemplateAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sauvegardé est introuvable.");
    }

    public async Task<BlockDefinitionModel> AddBlockFromTemplateAsync(
        Guid templateId,
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        var target = await GetTemplateAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche cible est introuvable.");
        if (target.Template.IsSystem) throw new InvalidOperationException("Un modèle intégré ne peut pas être modifié.");
        var source = await GetBlockTemplateAsync(blockTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");

        var now = DateTime.UtcNow;
        var block = new BlockDefinition
        {
            Id = Guid.NewGuid(),
            TemplateId = target.Template.Id,
            Name = source.Template.BlockName,
            DisplayOrder = 0
        };
        var createdFields = new List<FieldDefinition>();
        await _database.ExecuteTransactionAsync(connection =>
        {
            block.DisplayOrder = connection.Table<BlockDefinition>()
                .Where(item => item.TemplateId == target.Template.Id)
                .Count();
            connection.Insert(block);
            foreach (var sourceField in source.Fields.OrderBy(field => field.DisplayOrder))
            {
                var field = new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = block.Id,
                    Label = sourceField.Label,
                    FieldType = sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    OptionsJson = sourceField.OptionsJson
                };
                connection.Insert(field);
                createdFields.Add(field);
            }
            TouchTemplate(connection, target.Template.Id);
        }, cancellationToken);

        return new BlockDefinitionModel { Block = block, Fields = createdFields };
    }

    public Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        _structureService.AddFieldAsync(blockId, label, fieldType, cancellationToken);

    public Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default) =>
        _structureService.UpdateBlockAsync(block, cancellationToken);

    public Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default) =>
        _structureService.UpdateFieldAsync(field, cancellationToken);

    public Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default) =>
        _structureService.DeleteBlockAsync(blockId, cancellationToken);

    public Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default) =>
        _structureService.DeleteFieldAsync(fieldId, cancellationToken);

    public Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default) =>
        _structureService.MoveBlockAsync(templateId, blockId, offset, cancellationToken);

    public Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default) =>
        _structureService.MoveFieldAsync(blockId, fieldId, offset, cancellationToken);





    // Aucune suppression ni écrasement : seules les instances absentes sont créées.



    public Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default) =>
        _recordService.GetRecordForExternalEntityAsync(externalEntityId, cancellationToken);

    public Task SaveFieldValueAsync(Guid recordId, Guid fieldDefinitionId, string valueJson, CancellationToken cancellationToken = default) =>
        _recordService.SaveFieldValueAsync(recordId, fieldDefinitionId, valueJson, cancellationToken);

    public Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default) =>
        _recordService.SaveFieldValuesAsync(recordId, values, cancellationToken);

    public Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _recordService.CreateRecordAsync(templateId, cancellationToken);

    public Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default) =>
        _recordService.GetOrCreateRecordAsync(externalEntityId, templateId, cancellationToken);

    public Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default) =>
        _recordService.GetRecordAsync(recordId, cancellationToken);

    private Task<TemplateDefinition> LoadTemplateAsync(EntityTemplate template, CancellationToken cancellationToken) =>
        _templateReader.LoadAsync(template, cancellationToken);

    private async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.WaitAsync(cancellationToken);
    }

    private Task EnsureClientTableAsync(CancellationToken cancellationToken) =>
        _initializer.EnsureClientTableAsync(cancellationToken);

    private Task EnsureMeetingsObjectAsync(Guid templateId) =>
        _initializer.EnsureMeetingsObjectAsync(templateId);

    private static BlockDefinition? GetBlockInWorkspace(
        SQLiteConnection connection,
        Guid blockId,
        Guid workspaceId)
    {
        var block = connection.Find<BlockDefinition>(blockId);
        var template = block is null ? null : connection.Find<EntityTemplate>(block.TemplateId);
        return template?.WorkspaceId == workspaceId && template.IsSystem == false ? block : null;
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

    private static void DeleteFieldValuesForBlock(SQLiteConnection connection, BlockDefinition block)
    {
        connection.Execute(
            "DELETE FROM FieldValues WHERE EntityRecordId IN (SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
            "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
            block.TemplateId,
            block.Id);
    }

    private static void DeleteTemplateDefinitions(SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinition>()
            .Where(block => block.TemplateId == templateId)
            .ToList();
        foreach (var block in blocks)
        {
            DeleteFieldValuesForBlock(connection, block);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
        }
    }

}

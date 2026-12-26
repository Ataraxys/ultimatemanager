using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class SqliteDynamicFormService : IDynamicFormStructureEditingService, IDynamicFormRecordService, IAsyncDisposable
{
    private readonly SqliteDynamicFormQueryService _queryService;
    private readonly SqliteDynamicFormInitializer _initializer;
    private readonly SqliteDynamicFormStructureService _structureService;
    private readonly SqliteDynamicFormRecordService _recordService;
    private readonly SqliteDynamicFormTemplateService _templateService;
    private readonly Task _initializationTask;

    public SqliteDynamicFormService(
        IContactSchemaInitializer schemaInitializer,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormTemplateRepository templateRepository,
        IDynamicFormStructureRepository structureRepository,
        IDynamicFormBlockTemplateRepository blockTemplateRepository,
        IDynamicFormRecordRepository recordRepository)
    {
        ArgumentNullException.ThrowIfNull(schemaInitializer);
        ArgumentNullException.ThrowIfNull(structureRepository);
        _queryService = new SqliteDynamicFormQueryService(templateCatalog, EnsureInitializedAsync);
        _initializer = new SqliteDynamicFormInitializer(schemaInitializer);
        _initializationTask = _initializer.InitializeAsync();
        _structureService = new SqliteDynamicFormStructureService(
            structureRepository, blockTemplateRepository, EnsureInitializedAsync);
        _templateService = new SqliteDynamicFormTemplateService(templateRepository, EnsureInitializedAsync);
        _recordService = new SqliteDynamicFormRecordService(recordRepository);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default) =>
        _queryService.GetTemplatesAsync(cancellationToken);

    public Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _queryService.GetTemplateAsync(templateId, cancellationToken);

    public Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Entity", CancellationToken cancellationToken = default) =>
        _templateService.CreateTemplateAsync(name, entityType, cancellationToken);

    public Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default) =>
        _templateService.CloneTemplateAsync(sourceTemplateId, name, cancellationToken);

    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _templateService.DeleteTemplateAsync(templateId, cancellationToken);

    public Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) =>
        _structureService.AddBlockAsync(templateId, name, cancellationToken);
    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        _structureService.GetBlockTemplatesAsync(cancellationToken);

    public Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        _structureService.GetBlockTemplateAsync(blockTemplateId, cancellationToken);

    public Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default) =>
        _structureService.SaveBlockTemplateAsync(name, blockName, fields, cancellationToken);

    public Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        _structureService.AddBlockFromTemplateAsync(templateId, blockTemplateId, cancellationToken);

    public Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        _structureService.AddFieldAsync(blockId, label, fieldType, cancellationToken);

    public Task<FieldDefinition> AddStandaloneFieldAsync(Guid templateId, Guid pageId, string label, FieldType fieldType, CancellationToken cancellationToken = default) =>
        _structureService.AddStandaloneFieldAsync(templateId, pageId, label, fieldType, cancellationToken);

    public Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default) =>
        _structureService.UpdatePageLayoutAsync(templateId, pages, cancellationToken);

    public Task ReplaceStructureAsync(
        Guid templateId,
        IReadOnlyList<DynamicFormTemplateBlock> blocks,
        IReadOnlyList<DynamicFormTemplateField> standaloneFields,
        IReadOnlyList<DynamicFormTemplatePage> pages,
        CancellationToken cancellationToken = default) =>
        _structureService.ReplaceStructureAsync(templateId, blocks, standaloneFields, pages, cancellationToken);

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

    public Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) =>
        _structureService.MoveFieldToIndexAsync(blockId, fieldId, targetIndex, cancellationToken);

    public Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default) =>
        _structureService.MoveFieldToBlockAsync(sourceBlockId, targetBlockId, fieldId, targetIndex, cancellationToken);

    // Aucune suppression ni écrasement : seules les instances absentes sont créées.

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _recordService.GetRecordForExternalEntityAsync(externalEntityId, cancellationToken);
    }

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, string entityType, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _recordService.GetRecordForExternalEntityAsync(externalEntityId, entityType, cancellationToken);
    }

    public async Task SaveFieldValueAsync(Guid recordId, Guid fieldDefinitionId, string valueJson, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _recordService.SaveFieldValueAsync(recordId, fieldDefinitionId, valueJson, cancellationToken);
    }

    public async Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _recordService.SaveFieldValuesAsync(recordId, values, cancellationToken);
    }

    public async Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _recordService.CreateRecordAsync(templateId, cancellationToken);
    }

    public async Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _recordService.GetOrCreateRecordAsync(externalEntityId, templateId, cancellationToken);
    }

    public async Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        return await _recordService.GetRecordAsync(recordId, cancellationToken);
    }

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _initializationTask.WaitAsync(cancellationToken);
    }
}

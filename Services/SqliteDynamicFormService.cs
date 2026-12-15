using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class SqliteDynamicFormService : IDynamicFormService, IDynamicFormRecordService, IDynamicFormTemplateEditorService, IAsyncDisposable
{
    private readonly SqliteDynamicFormQueryService _queryService;
    private readonly SqliteDynamicFormInitializer _initializer;
    private readonly SqliteDynamicFormStructureService _structureService;
    private readonly SqliteDynamicFormRecordService _recordService;
    private readonly SqliteDynamicFormTemplateService _templateService;
    private readonly IDynamicFormStructureRepository _structureRepository;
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
        _structureRepository = structureRepository ?? throw new ArgumentNullException(nameof(structureRepository));
        _queryService = new SqliteDynamicFormQueryService(templateCatalog, EnsureInitializedAsync);
        _initializer = new SqliteDynamicFormInitializer(schemaInitializer);
        _initializationTask = _initializer.InitializeAsync();
        _structureService = new SqliteDynamicFormStructureService(blockTemplateRepository, EnsureInitializedAsync);
        _templateService = new SqliteDynamicFormTemplateService(templateRepository, EnsureInitializedAsync);
        _recordService = new SqliteDynamicFormRecordService(recordRepository);
    }

    // Compatibility constructor for existing harnesses and callers.
    public SqliteDynamicFormService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormTemplateRepository templateRepository,
        IDynamicFormStructureRepository structureRepository,
        IDynamicFormBlockTemplateRepository blockTemplateRepository,
        IDynamicFormRecordRepository recordRepository)
        : this(
            new SqliteContactSchemaInitializer(database, workspaceContext),
            templateCatalog,
            templateRepository,
            structureRepository,
            blockTemplateRepository,
            recordRepository)
    {
    }

    // Compatibility constructor for existing harnesses and callers; production DI injects the port.
    public SqliteDynamicFormService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormTemplateRepository templateRepository,
        IDynamicFormStructureRepository structureRepository,
        IDynamicFormBlockTemplateRepository blockTemplateRepository)
        : this(database, workspaceContext, templateCatalog, templateRepository, structureRepository,
            blockTemplateRepository, new SqliteDynamicFormRecordRepository(database, workspaceContext, templateCatalog))
    {
    }

    public SqliteDynamicFormService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormTemplateRepository templateRepository)
        : this(
            database,
            workspaceContext,
            templateCatalog,
            templateRepository,
            new SqliteDynamicFormStructureRepository(database, workspaceContext),
            new SqliteDynamicFormBlockTemplateRepository(database, workspaceContext))
    {
    }

    public SqliteDynamicFormService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IDynamicFormTemplateCatalog templateCatalog)
        : this(
            database,
            workspaceContext,
            templateCatalog,
            new SqliteDynamicFormTemplateRepository(database, workspaceContext, templateCatalog))
    {
    }

    // Retains the existing constructor used by the regression harness and legacy callers.
    public SqliteDynamicFormService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
        : this(database, workspaceContext, new SqliteDynamicFormTemplateCatalog(database, workspaceContext))
    {
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default) =>
        _queryService.GetTemplatesAsync(cancellationToken);

    public Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _queryService.GetTemplateAsync(templateId, cancellationToken);

    public Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default) =>
        _templateService.CloneTemplateAsync(sourceTemplateId, name, cancellationToken);

    public Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Entity", CancellationToken cancellationToken = default) =>
        _templateService.CreateTemplateAsync(name, entityType, cancellationToken);

    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _templateService.DeleteTemplateAsync(templateId, cancellationToken);

    public async Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var created = await _structureRepository.AddBlockAsync(templateId, name, cancellationToken);
        return new BlockDefinition
        {
            Id = created.Id,
            TemplateId = created.TemplateId,
            Name = created.Name,
            DisplayOrder = created.DisplayOrder
        };
    }

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) => _structureService.GetBlockTemplatesAsync(cancellationToken);

    public Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) => _structureService.GetBlockTemplateAsync(blockTemplateId, cancellationToken);

    public Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default) => _structureService.SaveBlockTemplateAsync(name, blockName, fields, cancellationToken);

    public Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) => _structureService.AddBlockFromTemplateAsync(templateId, blockTemplateId, cancellationToken);

    public async Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var created = await _structureRepository.AddFieldAsync(blockId, label, fieldType, cancellationToken);
        return new FieldDefinition
        {
            Id = created.Id,
            BlockDefinitionId = created.BlockId,
            Label = created.Label,
            FieldType = created.FieldType,
            DisplayOrder = created.DisplayOrder,
            OptionsJson = created.OptionsJson
        };
    }

    public async Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.UpdateBlockAsync(block.Id, block.Name, block.DisplayOrder, cancellationToken);
    }

    public async Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.UpdateFieldAsync(
            field.Id, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson, cancellationToken);
    }

    public async Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.DeleteBlockAsync(blockId, cancellationToken);
    }

    public async Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.DeleteFieldAsync(fieldId, cancellationToken);
    }

    public async Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.MoveBlockAsync(templateId, blockId, offset, cancellationToken);
    }

    public async Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        await _structureRepository.MoveFieldAsync(blockId, fieldId, offset, cancellationToken);
    }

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

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _initializationTask.WaitAsync(cancellationToken);
    }
}

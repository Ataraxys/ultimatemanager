using System.Text.Json;
using System.Globalization;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class SqliteDynamicFormService : IDynamicFormService, IAsyncDisposable
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteTemplateReader _templateReader;
    private readonly SqliteDynamicFormInitializer _initializer;
    private readonly SqliteDynamicFormStructureService _structureService;
    private readonly SqliteDynamicFormRecordService _recordService;
    private readonly SqliteDynamicFormTemplateService _templateService;
    private readonly Task _initializationTask;

    public SqliteDynamicFormService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _templateReader = new SqliteTemplateReader(database, workspaceContext);
        _initializer = new SqliteDynamicFormInitializer(database);
        _initializationTask = _initializer.InitializeAsync();
        _structureService = new SqliteDynamicFormStructureService(database, workspaceContext, EnsureInitializedAsync, GetTemplateAsync);
        _templateService = new SqliteDynamicFormTemplateService(database, workspaceContext, EnsureInitializedAsync, GetTemplateAsync, LoadTemplateAsync);
        _recordService = new SqliteDynamicFormRecordService(database, workspaceContext, EnsureInitializedAsync, GetTemplateAsync);

    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default)
    {
        await EnsureInitializedAsync(cancellationToken);
        var templates = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                               (template.IsReusable || template.IsSystem) &&
                               template.OwnerEntityId == null)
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

    public Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default) =>
        _templateService.CloneTemplateAsync(sourceTemplateId, name, cancellationToken);

    public Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Entity", CancellationToken cancellationToken = default) =>
        _templateService.CreateTemplateAsync(name, entityType, cancellationToken);

    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        _templateService.DeleteTemplateAsync(templateId, cancellationToken);

    public Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) =>
        _structureService.AddBlockAsync(templateId, name, cancellationToken);

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) => _structureService.GetBlockTemplatesAsync(cancellationToken);

    public Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) => _structureService.GetBlockTemplateAsync(blockTemplateId, cancellationToken);

    public Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default) => _structureService.SaveBlockTemplateAsync(name, blockName, fields, cancellationToken);

    public Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) => _structureService.AddBlockFromTemplateAsync(templateId, blockTemplateId, cancellationToken);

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

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _initializationTask.WaitAsync(cancellationToken);
    }


}

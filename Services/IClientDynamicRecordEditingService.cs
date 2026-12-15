using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Client dynamic-record workflow: record loading/value persistence plus the structural
/// operations exposed while editing a client's dynamic form.
/// </summary>
public interface IClientDynamicRecordEditingService : IClientDynamicFormQueryService
{
    Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default);
    Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default);
    Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default);
    Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default);
    Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default);
    Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default);
    Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default);
    Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default);
    Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default);
    Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default);
    Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default);
    Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default);
}

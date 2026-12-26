using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Shared structural editing capabilities for dynamic-form templates.
/// Keeping these operations in one contract prevents each presentation workflow
/// from redefining the same block and field mutations.
/// </summary>
public interface IDynamicFormStructureEditingService : IDynamicFormQueryService
{
    Task<BlockDefinition> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default);
    Task<BlockTemplateDefinition> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<FieldDefinition> fields, CancellationToken cancellationToken = default);
    Task<BlockDefinitionModel> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default);
    Task<FieldDefinition> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default);
    Task<FieldDefinition> AddStandaloneFieldAsync(Guid templateId, Guid pageId, string label, FieldType fieldType, CancellationToken cancellationToken = default);
    Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default);
    Task ReplaceStructureAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateBlock> blocks, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplateField> standaloneFields, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default);
    Task UpdateBlockAsync(BlockDefinition block, CancellationToken cancellationToken = default);
    Task UpdateFieldAsync(FieldDefinition field, CancellationToken cancellationToken = default);
    Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default);
    Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default);
    Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default);
    Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default);
}

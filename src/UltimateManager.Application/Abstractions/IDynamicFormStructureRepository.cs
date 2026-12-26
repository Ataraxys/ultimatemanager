using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Owns dynamic-form structure mutations.
/// Implementations must enforce workspace isolation and reject system templates.
/// </summary>
public interface IDynamicFormStructureRepository
{
    Task<DynamicFormStructureBlock> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default);
    Task<DynamicFormStructureField> AddFieldAsync(Guid blockId, string label, FieldType fieldType, CancellationToken cancellationToken = default);
    Task<DynamicFormStructureField> AddStandaloneFieldAsync(Guid templateId, Guid pageId, string label, FieldType fieldType, CancellationToken cancellationToken = default);
    Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default);
    Task ReplaceStructureAsync(Guid templateId, IReadOnlyList<DynamicFormTemplateBlock> blocks, IReadOnlyList<DynamicFormTemplateField> standaloneFields, IReadOnlyList<DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default);
    Task UpdateBlockAsync(Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default);
    Task UpdateFieldAsync(Guid fieldId, string label, FieldType fieldType, int displayOrder, string optionsJson, CancellationToken cancellationToken = default);
    Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default);
    Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default);
    Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldToIndexAsync(Guid blockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default);
    Task MoveFieldToBlockAsync(Guid sourceBlockId, Guid targetBlockId, Guid fieldId, int targetIndex, CancellationToken cancellationToken = default);
}

public sealed record DynamicFormStructureBlock(Guid Id, Guid TemplateId, string Name, int DisplayOrder);

public sealed record DynamicFormStructureField(
    Guid Id,
    Guid TemplateId,
    Guid? BlockId,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Owns creation of generic dynamic-form blocks and fields.
/// Implementations must enforce workspace isolation and reject system templates.
/// </summary>
public interface IDynamicFormStructureRepository
{
    Task<DynamicFormStructureBlock> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default);

    Task<DynamicFormStructureField> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken = default);
}

public sealed record DynamicFormStructureBlock(
    Guid Id,
    Guid TemplateId,
    string Name,
    int DisplayOrder);

public sealed record DynamicFormStructureField(
    Guid Id,
    Guid BlockId,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

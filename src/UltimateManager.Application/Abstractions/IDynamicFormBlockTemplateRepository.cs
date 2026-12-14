using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Manages reusable block templates within the active workspace.
/// </summary>
public interface IDynamicFormBlockTemplateRepository
{
    Task<IReadOnlyList<DynamicFormBlockTemplate>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<DynamicFormBlockTemplate?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<DynamicFormBlockTemplate> SaveAsync(string name, string blockName, IReadOnlyList<DynamicFormBlockTemplateField> fields, CancellationToken cancellationToken = default);
    Task<DynamicFormBlockTemplateBlock> AddToTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default);
}

public sealed record DynamicFormBlockTemplate(
    Guid Id, Guid WorkspaceId, string Name, string BlockName, DateTime CreatedAt, DateTime UpdatedAt,
    IReadOnlyList<DynamicFormBlockTemplateField> Fields);

public sealed record DynamicFormBlockTemplateField(
    Guid Id, string Label, FieldType FieldType, int DisplayOrder, string OptionsJson);

public sealed record DynamicFormBlockTemplateBlock(
    Guid Id, Guid TemplateId, string Name, int DisplayOrder,
    IReadOnlyList<DynamicFormBlockTemplateField> Fields);

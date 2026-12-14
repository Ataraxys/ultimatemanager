using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Read model for a reusable or system dynamic-form template.
/// Contains application data only; it deliberately exposes no SQLite or MAUI types.
/// </summary>
public sealed record DynamicFormTemplateField(
    Guid Id,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

public sealed record DynamicFormTemplateBlock(
    Guid Id,
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicFormTemplateField> Fields);

public sealed record DynamicFormTemplate(
    Guid Id,
    Guid WorkspaceId,
    Guid? OwnerEntityId,
    string OwnerEntityType,
    string Name,
    string EntityType,
    bool IsReusable,
    bool IsSystem,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<DynamicFormTemplateBlock> Blocks);

/// <summary>
/// Reads the templates available to the active workspace.
/// Implementations are responsible for enforcing workspace isolation.
/// </summary>
public interface IDynamicFormTemplateCatalog
{
    Task<IReadOnlyList<DynamicFormTemplate>> GetAvailableAsync(
        CancellationToken cancellationToken = default);

    Task<DynamicFormTemplate?> GetByIdAsync(
        Guid templateId,
        CancellationToken cancellationToken = default);
}

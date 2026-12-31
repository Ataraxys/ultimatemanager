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
    string OptionsJson,
    Guid? SourceFieldDefinitionId = null);

public sealed record DynamicFormTemplateBlock(
    Guid Id,
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicFormTemplateField> Fields);

/// <summary>
/// Ordered page composition. Items reference existing field/block definitions by stable ID;
/// field definitions and values remain independently persisted.
/// </summary>
public sealed record DynamicFormTemplatePageLayout(IReadOnlyList<DynamicFormTemplatePage> Pages);

public sealed record DynamicFormTemplatePage(
    Guid Id,
    string Title,
    int DisplayOrder,
    IReadOnlyList<DynamicFormTemplatePageItem> Items);

public sealed record DynamicFormTemplatePageItem(
    string Type,
    Guid? BlockId,
    Guid? FieldId,
    int DisplayOrder,
    Guid? ObjectId = null,
    string? ObjectKey = null);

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
    IReadOnlyList<DynamicFormTemplateBlock> Blocks,
    IReadOnlyList<DynamicFormTemplatePage>? Pages = null,
    IReadOnlyList<DynamicFormTemplateField>? StandaloneFields = null);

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

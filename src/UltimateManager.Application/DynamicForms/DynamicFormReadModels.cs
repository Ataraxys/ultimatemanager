using UltimateManager.Domain.DynamicForms;

namespace UltimateManager.Application.DynamicForms;

/// <summary>
/// Read-only application model for a dynamic form template.
/// Deliberately contains no SQLite persistence rows or MAUI types.
/// </summary>
public sealed record DynamicTemplateDto(
    Guid Id,
    Guid WorkspaceId,
    string Name,
    string EntityType,
    Guid? OwnerClientId,
    bool IsSystem,
    bool IsReusable,
    IReadOnlyList<DynamicBlockDto> Blocks);

public sealed record DynamicBlockDto(
    Guid Id,
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicFieldDto> Fields);

public sealed record DynamicFieldDto(
    Guid Id,
    Guid LogicalId,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

/// <summary>
/// Read-only application model for a dynamic record and its current values.
/// Field values remain keyed by stable field-definition identifiers.
/// </summary>
public sealed record DynamicRecordDto(
    Guid Id,
    Guid ExternalEntityId,
    string EntityType,
    IReadOnlyList<DynamicBlockInstanceDto> Blocks,
    Guid TemplateId = default);

public sealed record DynamicBlockInstanceDto(
    Guid Id,
    Guid DefinitionId,
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicFieldDto> Fields,
    IReadOnlyList<DynamicFieldValueDto> Values);

public sealed record DynamicFieldValueDto(
    Guid FieldDefinitionId,
    string ValueJson);

/// <summary>Read-only application model for reusable block templates.</summary>
public sealed record DynamicBlockTemplateDto(
    Guid Id,
    string Name,
    string BlockName,
    IReadOnlyList<DynamicBlockTemplateFieldDto> Fields);

public sealed record DynamicBlockTemplateFieldDto(
    Guid Id,
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

/// <summary>Input for creating a reusable block template.</summary>
public sealed record DynamicBlockTemplateFieldInput(
    string Label,
    FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

/// <summary>Platform-neutral draft structure used to create a contact and its first dynamic record atomically.</summary>
public sealed record DynamicDraftBlockInput(
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicDraftFieldInput> Fields);

public sealed record DynamicDraftFieldInput(
    Guid DraftFieldId,
    Guid LogicalId,
    string Label,
    UltimateManager.Domain.DynamicForms.FieldType FieldType,
    int DisplayOrder,
    string OptionsJson);

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Owns dynamic-form record and field-value persistence. Contracts expose application
/// records only; SQLite rows and MAUI presentation models stay outside this boundary.
/// Implementations must enforce workspace and template ownership.
/// </summary>
public interface IDynamicFormRecordRepository
{
    Task<DynamicFormRecord?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default);
    Task<DynamicFormRecord?> GetRecordForExternalEntityAsync(Guid externalEntityId, string entityType, CancellationToken cancellationToken = default);
    Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default);
    Task<DynamicFormRecord> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<DynamicFormRecord> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default);
    Task<DynamicFormRecord?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DynamicFormRecord>> GetRecordsAsync(IReadOnlyCollection<Guid> recordIds, CancellationToken cancellationToken = default);
}

public sealed record DynamicFormRecord(
    Guid Id,
    Guid WorkspaceId,
    Guid TemplateId,
    Guid ExternalEntityId,
    string EntityType,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    IReadOnlyList<DynamicFormRecordBlock> Blocks,
    IReadOnlyList<DynamicFormRecordStandaloneField>? StandaloneFields = null);

public sealed record DynamicFormRecordBlock(
    Guid Id,
    Guid BlockDefinitionId,
    string Name,
    int DisplayOrder,
    IReadOnlyList<DynamicFormRecordFieldValue> Values);

public sealed record DynamicFormRecordFieldValue(
    Guid Id,
    Guid FieldDefinitionId,
    string ValueJson,
    DateTime UpdatedAt);

public sealed record DynamicFormRecordStandaloneField(
    DynamicFormTemplateField Definition,
    DynamicFormRecordFieldValue? Value);

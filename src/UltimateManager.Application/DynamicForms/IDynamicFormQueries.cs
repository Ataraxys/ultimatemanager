namespace UltimateManager.Application.DynamicForms;

/// <summary>
/// Read-only queries for dynamic forms. The returned models are application DTOs;
/// implementations must not expose SQLite rows, MAUI models, or persistence entities.
/// </summary>
public interface IDynamicFormQueries
{
    Task<IReadOnlyList<DynamicTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default);
    Task<DynamicTemplateDto?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DynamicBlockTemplateDto>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default);
    Task<DynamicRecordDto?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default);
    Task<DynamicRecordDto?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default);
}

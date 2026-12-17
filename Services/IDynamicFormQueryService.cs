using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Read-only Dynamic Forms facade for MAUI presentation consumers.
/// Returned models are presentation compatibility models; Application contracts remain framework-independent.
/// </summary>
public interface IDynamicFormQueryService
{
    Task<IReadOnlyList<TemplateDefinition>> GetTemplatesAsync(CancellationToken cancellationToken = default);
    Task<TemplateDefinition?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default);
    Task<EntityRecordModel?> GetRecordForExternalEntityAsync(Guid externalEntityId, string entityType, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default);
    Task<BlockTemplateDefinition?> GetBlockTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default);
    Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default);
}

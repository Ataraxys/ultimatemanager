using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Record access and value persistence used by dynamic record presentation.
/// </summary>
public interface IDynamicFormRecordService : IDynamicFormQueryService
{
    Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default);
    Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default);
}

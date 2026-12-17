using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Client dynamic-record workflow: record loading/value persistence plus shared
/// dynamic-form structure editing capabilities.
/// </summary>
public interface IClientDynamicRecordEditingService : IClientDynamicFormQueryService, IDynamicFormStructureEditingService
{
    Task<EntityRecordModel> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default);
    Task SaveFieldValuesAsync(Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default);
}

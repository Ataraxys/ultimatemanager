using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Client-specific orchestration built on top of the generic dynamic-form engine.
/// Kept separate so the form engine does not depend on Contacts.
/// </summary>
public interface IClientDynamicFormService : IDynamicFormService
{
    new Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Client", CancellationToken cancellationToken = default);

    Task<TemplateDefinition> EnsureClientTemplateAsync(Guid externalEntityId, Guid sourceTemplateId, CancellationToken cancellationToken = default);

    Task<EntityRecordModel> CreateClientWithDraftAsync(
        Client client,
        TemplateDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);

    Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default);

    Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default);

    Task<int> ApplyTemplateToClientsAsync(
        Guid templateId,
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default);
}

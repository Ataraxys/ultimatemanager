using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Contact editing workflow used by the contact editor screen.
/// Exposes only the read, template provisioning, draft creation and client-template persistence operations required there.
/// Template assignment is handled by IClientTemplateAssignmentService.
/// </summary>
public interface IClientDynamicFormEditingService : IDynamicFormQueryService
{
    Task<TemplateDefinition> EnsureClientTemplateAsync(Guid externalEntityId, Guid sourceTemplateId, CancellationToken cancellationToken = default);
    Task<EntityRecordModel> CreateClientWithDraftAsync(Client client, TemplateDefinition draft, IReadOnlyDictionary<Guid, string> fieldValues, CancellationToken cancellationToken = default);
    Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default);
    Task UpdatePageLayoutAsync(Guid templateId, IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> pages, CancellationToken cancellationToken = default);
}

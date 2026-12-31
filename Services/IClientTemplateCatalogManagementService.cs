using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Catalog operations available to the client-template management screen.
/// </summary>
public interface IClientTemplateCatalogManagementService : IDynamicFormQueryService
{
    Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Client", CancellationToken cancellationToken = default);
    Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<ContactTemplatePropagationPreview> PreviewTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default);
    Task<int> ApplyTemplateToAllClientsAsync(Guid templateId, CancellationToken cancellationToken = default);
}

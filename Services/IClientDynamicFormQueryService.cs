using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Contact-specific template resolution plus read access required by contact presentation.
/// </summary>
public interface IClientDynamicFormQueryService : IDynamicFormQueryService
{
    Task<TemplateDefinition> EnsureClientTemplateAsync(
        Guid externalEntityId,
        Guid sourceTemplateId,
        CancellationToken cancellationToken = default);
}

using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility adapter for template lifecycle operations.
/// Persistence is delegated to the Application port; legacy MAUI models stay at this boundary.
/// </summary>
internal sealed class SqliteDynamicFormTemplateService
{
    private readonly IDynamicFormTemplateRepository _repository;
    private readonly Func<CancellationToken, Task> _ensureInitialized;

    public SqliteDynamicFormTemplateService(
        IDynamicFormTemplateRepository repository,
        Func<CancellationToken, Task> ensureInitialized)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _ensureInitialized = ensureInitialized ?? throw new ArgumentNullException(nameof(ensureInitialized));
    }

    internal async Task<TemplateDefinition> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _repository.CloneAsync(sourceTemplateId, name, cancellationToken);
        return DynamicFormTemplatePresentationMapper.ToPresentation(template);
    }

    internal async Task<TemplateDefinition> CreateTemplateAsync(
        string name,
        string entityType = "Entity",
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        var template = await _repository.CreateAsync(name, entityType, cancellationToken);
        return DynamicFormTemplatePresentationMapper.ToPresentation(template);
    }

    internal async Task DeleteTemplateAsync(
        Guid templateId,
        CancellationToken cancellationToken = default)
    {
        await _ensureInitialized(cancellationToken);
        await _repository.DeleteAsync(templateId, cancellationToken);
    }
}

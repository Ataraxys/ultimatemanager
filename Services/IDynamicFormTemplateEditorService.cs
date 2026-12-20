using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Template-specific operations layered on the shared dynamic-form structure editor.
/// </summary>
public interface IDynamicFormTemplateEditorService : IDynamicFormStructureEditingService
{
    Task<TemplateDefinition> CreateTemplateAsync(string name, string entityType = "Entity", CancellationToken cancellationToken = default);
    Task<TemplateDefinition> CloneTemplateAsync(Guid sourceTemplateId, string name, CancellationToken cancellationToken = default);
    Task<TemplateDefinition> SaveClientTemplateAsync(Guid clientTemplateId, string name, CancellationToken cancellationToken = default);
}

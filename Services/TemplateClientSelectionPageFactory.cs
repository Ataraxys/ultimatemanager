using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.Views;

/// <summary>
/// Creates the modal client-selection page with its required application services.
/// Keeps transient page construction and caller-specific exclusions at the UI boundary.
/// </summary>
public sealed class TemplateClientSelectionPageFactory(
    IClientService clientService,
    IClientTemplateAssignmentService templateAssignmentService,
    IAutomaticBackupService automaticBackupService)
{
    public TemplateClientSelectionPage Create(EntityTemplate template, Guid? excludedClientId = null)
    {
        ArgumentNullException.ThrowIfNull(template);

        return new TemplateClientSelectionPage(
            template,
            clientService,
            templateAssignmentService,
            automaticBackupService,
            excludedClientId);
    }
}

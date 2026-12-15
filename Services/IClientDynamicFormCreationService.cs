using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Narrow contact-creation capability used by the contact import presentation.
/// Kept in the MAUI host because its contract intentionally uses presentation models.
/// </summary>
public interface IClientDynamicFormCreationService
{
    Task<EntityRecordModel> CreateClientWithDraftAsync(
        Client client,
        TemplateDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);
}

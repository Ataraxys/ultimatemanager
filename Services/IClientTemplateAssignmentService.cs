using UltimateManager.Application.Abstractions;

namespace UltimateManager.Services;

/// <summary>
/// Assigns an existing reusable template to an explicitly selected set of clients.
/// Kept separate from the broader client dynamic-form facade so selection screens
/// depend only on the operation they invoke.
/// </summary>
public interface IClientTemplateAssignmentService
{
    Task<ContactTemplatePropagationPreview> PreviewTemplateToClientsAsync(
        Guid templateId,
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default);

    Task<int> ApplyTemplateToClientsAsync(
        Guid templateId,
        IReadOnlyCollection<Guid> clientIds,
        CancellationToken cancellationToken = default);
}

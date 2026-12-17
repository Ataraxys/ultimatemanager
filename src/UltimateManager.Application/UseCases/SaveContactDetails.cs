using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Coordinates the workspace-scoped persistence of contact details and dynamic field values.
/// Transaction boundaries remain owned by the repository adapter.
/// </summary>
public sealed class SaveContactDetails
{
    private readonly IContactDetailsRepository _repository;
    private readonly IWorkspaceContext _workspaceContext;

    public SaveContactDetails(
        IContactDetailsRepository repository,
        IWorkspaceContext workspaceContext)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<Contact> ExecuteAsync(
        Contact contact,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(fieldValues);

        if (contact.Id == Guid.Empty)
            throw new ArgumentException("A contact identifier is required.", nameof(contact));
        if (recordId == Guid.Empty)
            throw new ArgumentException("A dynamic record identifier is required.", nameof(recordId));

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        if (contact.WorkspaceId != _workspaceContext.WorkspaceId)
            throw new InvalidOperationException("The contact does not belong to the active workspace.");

        return await _repository.SaveAsync(contact, recordId, fieldValues, cancellationToken);
    }
}

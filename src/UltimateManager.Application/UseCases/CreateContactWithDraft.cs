using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.UseCases;

/// <summary>
/// Coordinates the creation of a Contact and its initial dynamic-form draft.
/// Atomic persistence is delegated to the Contact draft repository.
/// </summary>
public sealed class CreateContactWithDraft
{
    private readonly IWorkspaceContext _workspaceContext;
    private readonly IContactDraftRepository _repository;

    public CreateContactWithDraft(
        IWorkspaceContext workspaceContext,
        IContactDraftRepository repository)
    {
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public async Task<Guid> ExecuteAsync(
        Contact contact,
        ContactDraftDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(fieldValues);

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        if (workspaceId == Guid.Empty || contact.WorkspaceId != workspaceId)
            throw new InvalidOperationException("Le contact doit appartenir à l’espace de travail actif.");
        if (contact.Id == Guid.Empty)
            throw new ArgumentException("L’identifiant du contact est requis.", nameof(contact));
        if (draft.Blocks is null)
            throw new ArgumentException("La structure initiale du contact est invalide.", nameof(draft));

        return await _repository.CreateAsync(contact, draft, fieldValues, cancellationToken);
    }
}

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Deletes a contact and its contact-owned persistence graph within the active workspace.
/// </summary>
public interface IContactDeletionRepository
{
    Task DeleteAsync(Guid contactId, CancellationToken cancellationToken = default);
}

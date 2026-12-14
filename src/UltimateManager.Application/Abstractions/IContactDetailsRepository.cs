using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Atomically persists Contact details and the values belonging to its dynamic record.
/// </summary>
public interface IContactDetailsRepository
{
    Task<Contact> SaveAsync(
        Contact contact,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);
}

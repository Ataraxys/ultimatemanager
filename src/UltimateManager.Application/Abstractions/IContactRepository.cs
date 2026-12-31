using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Persistence port for workspace-scoped contacts.
/// Implementations must enforce workspace isolation and preserve creation metadata on updates.
/// </summary>
public interface IContactRepository
{
    Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Contact>> GetDirectoryAsync(CancellationToken cancellationToken = default);
    Task<Contact?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default);
    Task<Contact> CreateAsync(Contact contact, CancellationToken cancellationToken = default);
    Task<Contact> UpdateAsync(Contact contact, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Contact>> SearchAsync(string searchText, CancellationToken cancellationToken = default);
}

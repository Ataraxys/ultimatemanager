using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>Workspace-scoped persistence port for manually managed WhatsApp groups.</summary>
public interface IWhatsAppGroupRepository
{
    Task<IReadOnlyList<WhatsAppGroup>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WhatsAppGroup>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default);
    Task<WhatsAppGroup?> GetByIdAsync(Guid groupId, CancellationToken cancellationToken = default);
    Task<WhatsAppGroup> SaveAsync(WhatsAppGroup group, CancellationToken cancellationToken = default);
    Task SetContactsAsync(Guid groupId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken = default);
    Task AddContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default);
    Task RemoveContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid groupId, CancellationToken cancellationToken = default);
}
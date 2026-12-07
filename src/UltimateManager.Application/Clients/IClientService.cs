using UltimateManager.Domain.Clients;

namespace UltimateManager.Application.Clients;

/// <summary>Application-facing contact operations; persistence is supplied by an adapter.</summary>
public interface IClientService
{
    Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default);
    Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default);
}

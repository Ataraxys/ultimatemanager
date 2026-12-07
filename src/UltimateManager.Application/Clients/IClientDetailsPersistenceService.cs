using UltimateManager.Domain.Clients;

namespace UltimateManager.Application.Clients;

/// <summary>Persists contact data and its dynamic record as one application operation.</summary>
public interface IClientDetailsPersistenceService
{
    Task SaveAsync(
        Client client,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);
}

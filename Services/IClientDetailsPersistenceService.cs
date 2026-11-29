using UltimateManager.Models;

namespace UltimateManager.Services;

public interface IClientDetailsPersistenceService
{
    Task SaveAsync(
        Client client,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);
}

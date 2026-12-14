using UltimateManager.Application.Abstractions;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI compatibility wrapper. Transactional contact deletion lives in Infrastructure.
/// </summary>
internal sealed class SqliteClientDeletionService
{
    private readonly IContactDeletionRepository _repository;

    public SqliteClientDeletionService(IContactDeletionRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    internal Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        _repository.DeleteAsync(id, cancellationToken);
}

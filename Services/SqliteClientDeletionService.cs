using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Contacts;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI compatibility wrapper. Transactional contact deletion lives in Infrastructure.
/// </summary>
internal sealed class SqliteClientDeletionService
{
    private readonly IContactDeletionRepository _repository;

    public SqliteClientDeletionService(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _repository = new SqliteContactDeletionRepository(database, workspaceContext);
    }

    internal Task DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
        _repository.DeleteAsync(id, cancellationToken);
}

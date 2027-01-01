using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>Workspace-scoped SQLite implementation of the editable shared tag catalog.</summary>
public sealed class SqliteWorkspaceTagCatalog : IWorkspaceTagCatalog
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteWorkspaceTagCatalog(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<IReadOnlyList<WorkspaceTag>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        return await _database.ReadAsync(async connection =>
        {
            var rows = await connection.Table<WorkspaceTagRow>()
                .Where(item => item.WorkspaceId == workspaceId)
                .OrderBy(item => item.Name)
                .ToListAsync();
            return (IReadOnlyList<WorkspaceTag>)rows
                .Select(ContactTagPersistence.ToDomain)
                .ToArray();
        }, cancellationToken);
    }

    public async Task<WorkspaceTag> SetColorAsync(
        Guid tagId,
        int colorIndex,
        CancellationToken cancellationToken = default)
    {
        if (tagId == Guid.Empty)
            throw new ArgumentException("L’identifiant du tag est obligatoire.", nameof(tagId));
        if (colorIndex is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(colorIndex), "La couleur doit appartenir à la palette de dix couleurs.");

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        WorkspaceTag? updated = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var row = connection.Find<WorkspaceTagRow>(tagId);
            if (row is null || row.WorkspaceId != workspaceId)
                throw new InvalidOperationException("Le tag n’existe pas dans l’espace de travail actif.");

            row.ColorIndex = colorIndex;
            row.UpdatedAt = DateTime.UtcNow;
            if (connection.Update(row) != 1)
                throw new InvalidOperationException("La couleur du tag n’a pas été enregistrée.");
            updated = ContactTagPersistence.ToDomain(row);
        }, cancellationToken);

        return updated ?? throw new InvalidOperationException("La couleur du tag n’a pas été enregistrée.");
    }
}

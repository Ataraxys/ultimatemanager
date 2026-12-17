using UltimateManager.Application.Abstractions;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Reads lossless contact backup snapshots without exposing SQLite rows to MAUI.
/// Raw TagsJson is preserved for backward-compatible backup files.
/// </summary>
public sealed class SqliteContactBackupRepository : IContactBackupRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactBackupRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<IReadOnlyList<ContactBackupSnapshot>> GetWorkspaceContactsAsync(
        CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.QueryAsync<ContactRow>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId), cancellationToken);

        return rows.Select(row => new ContactBackupSnapshot(
            row.Id,
            row.WorkspaceId,
            row.Identity,
            row.FirstName,
            row.LastName,
            row.TagsJson,
            row.PhoneNumber,
            row.Email,
            row.Address,
            row.PostalCode,
            row.City,
            row.Country,
            row.Latitude,
            row.Longitude,
            row.Comment,
            row.CreatedAt,
            row.UpdatedAt)).ToList();
    }
}

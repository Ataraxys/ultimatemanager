using System.Text.Json;
using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// SQLite adapter for the Application contact repository port.
/// It maps the legacy Clients table without leaking SQLite types into Application or Domain.
/// </summary>
public sealed class SqliteContactRepository : IContactRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<IReadOnlyList<Contact>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureWorkspaceAsync(cancellationToken);
        var rows = await _database.ReadAsync(connection => connection.QueryAsync<ContactRow>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<Contact>> GetDirectoryAsync(CancellationToken cancellationToken = default)
    {
        await EnsureWorkspaceAsync(cancellationToken);
        // Keep the directory payload intentionally small. Detail-only address,
        // coordinates and comment are loaded by GetByIdAsync when a contact opens.
        var rows = await _database.ReadAsync(connection => connection.QueryAsync<ContactRow>(
            "SELECT Id, WorkspaceId, Identity, FirstName, LastName, TagsJson, PhoneNumber, Email, City, UpdatedAt, CreatedAt FROM Clients WHERE WorkspaceId = ? ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<Contact?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await EnsureWorkspaceAsync(cancellationToken);
        var row = await _database.ReadAsync(connection => connection.FindAsync<ContactRow>(id), cancellationToken);
        return row?.WorkspaceId == _workspaceContext.WorkspaceId ? Map(row) : null;
    }

    public async Task<IReadOnlyList<Contact>> GetByIdsAsync(IReadOnlyCollection<Guid> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var distinctIds = ids.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (distinctIds.Length == 0) return [];

        await EnsureWorkspaceAsync(cancellationToken);
        var contacts = new List<Contact>(distinctIds.Length);
        // Stay below SQLite's variable limit on older Android SQLite builds.
        foreach (var batch in distinctIds.Chunk(500))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rows = await _database.ReadAsync(connection => connection.Table<ContactRow>()
                .Where(row => row.WorkspaceId == _workspaceContext.WorkspaceId && batch.Contains(row.Id))
                .ToListAsync(), cancellationToken);
            contacts.AddRange(rows.Select(Map));
        }
        return contacts;
    }

    public async Task<Contact> CreateAsync(Contact contact, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        await EnsureWorkspaceAsync(cancellationToken);
        var row = Map(WithWorkspace(contact, _workspaceContext.WorkspaceId));
        await _database.ExecuteWriteAsync(connection => connection.InsertAsync(row), cancellationToken);
        return Map(row);
    }

    public async Task<Contact> UpdateAsync(Contact contact, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        await EnsureWorkspaceAsync(cancellationToken);
        ContactRow? updated = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Find<ContactRow>(contact.Id);
            if (existing is null || existing.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le contact n’existe pas dans l’espace de travail actif.");

            var candidate = Map(WithWorkspace(contact, existing.WorkspaceId));
            candidate.CreatedAt = existing.CreatedAt;
            connection.Update(candidate);
            updated = candidate;
        }, cancellationToken);
        return Map(updated ?? throw new InvalidOperationException("La mise à jour du contact n'a pas été effectuée."));
    }

    public async Task<IReadOnlyList<Contact>> SearchAsync(string searchText, CancellationToken cancellationToken = default)
    {
        await EnsureWorkspaceAsync(cancellationToken);
        var escapedSearchText = (searchText ?? string.Empty).Trim()
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
        var pattern = $"%{escapedSearchText}%";
        var rows = await _database.ReadAsync(connection => connection.QueryAsync<ContactRow>(
            "SELECT * FROM Clients WHERE WorkspaceId = ? AND (Identity LIKE ? ESCAPE '\\' OR FirstName LIKE ? ESCAPE '\\' OR LastName LIKE ? ESCAPE '\\' OR TagsJson LIKE ? ESCAPE '\\' OR City LIKE ? ESCAPE '\\' OR PhoneNumber LIKE ? ESCAPE '\\') ORDER BY Identity, LastName, FirstName",
            _workspaceContext.WorkspaceId, pattern, pattern, pattern, pattern, pattern, pattern), cancellationToken);
        return rows.Select(Map).ToList();
    }

    private Task EnsureWorkspaceAsync(CancellationToken cancellationToken) =>
        _workspaceContext.EnsureInitializedAsync(cancellationToken);

    private static ContactRow Map(Contact contact) => new()
    {
        Id = contact.Id,
        WorkspaceId = contact.WorkspaceId,
        Identity = contact.Identity,
        FirstName = contact.FirstName,
        LastName = contact.LastName,
        TagsJson = JsonSerializer.Serialize(contact.Tags),
        PhoneNumber = contact.PhoneNumber,
        Email = contact.Email,
        Address = contact.Address,
        PostalCode = contact.PostalCode,
        City = contact.City,
        Country = contact.Country,
        Latitude = contact.Latitude,
        Longitude = contact.Longitude,
        Comment = contact.Comment,
        CreatedAt = contact.CreatedAt,
        UpdatedAt = contact.UpdatedAt
    };

    private static Contact Map(ContactRow row)
    {
        IReadOnlyList<string> tags;
        try { tags = JsonSerializer.Deserialize<List<string>>(row.TagsJson) ?? []; }
        catch (JsonException) { tags = []; }

        return new Contact
        {
            Id = row.Id,
            WorkspaceId = row.WorkspaceId,
            Identity = row.Identity,
            FirstName = row.FirstName,
            LastName = row.LastName,
            Tags = tags,
            PhoneNumber = row.PhoneNumber,
            Email = row.Email,
            Address = row.Address,
            PostalCode = row.PostalCode,
            City = row.City,
            Country = row.Country,
            Latitude = row.Latitude,
            Longitude = row.Longitude,
            Comment = row.Comment,
            CreatedAt = row.CreatedAt,
            UpdatedAt = row.UpdatedAt
        };
    }

    private static Contact WithWorkspace(Contact source, Guid workspaceId) => new()
    {
        Id = source.Id == Guid.Empty ? Guid.NewGuid() : source.Id,
        WorkspaceId = workspaceId,
        Identity = source.Identity,
        FirstName = source.FirstName,
        LastName = source.LastName,
        Tags = source.Tags,
        PhoneNumber = source.PhoneNumber,
        Email = source.Email,
        Address = source.Address,
        PostalCode = source.PostalCode,
        City = source.City,
        Country = source.Country,
        Latitude = source.Latitude,
        Longitude = source.Longitude,
        Comment = source.Comment,
        CreatedAt = source.CreatedAt == default ? DateTime.UtcNow : source.CreatedAt,
        UpdatedAt = source.UpdatedAt
    };
}

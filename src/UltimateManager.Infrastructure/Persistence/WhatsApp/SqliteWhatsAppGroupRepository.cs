using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.WhatsApp;

/// <summary>SQLite adapter enforcing active-workspace ownership for groups and contacts.</summary>
public sealed class SqliteWhatsAppGroupRepository : IWhatsAppGroupRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspace;
    private readonly SqliteMigrationRunner _migrations;

    public SqliteWhatsAppGroupRepository(ISqliteDatabase database, IWorkspaceContext workspace)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _migrations = new SqliteMigrationRunner(database, SqliteMigrationCatalog.Create(workspace));
    }

    private async Task EnsureAsync(CancellationToken token)
    {
        await _workspace.EnsureInitializedAsync(token);
        await _migrations.EnsureAppliedAsync(token);
    }

    public async Task<IReadOnlyList<WhatsAppGroup>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        var rows = await _database.ReadAsync(c => c.Table<WhatsAppGroupRow>()
            .Where(x => x.WorkspaceId == _workspace.WorkspaceId).OrderBy(x => x.Name).ToListAsync(), cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<IReadOnlyList<WhatsAppGroup>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        var rows = await _database.ReadAsync(async c =>
        {
            var links = await c.Table<ContactWhatsAppGroupRow>()
                .Where(x => x.WorkspaceId == _workspace.WorkspaceId && x.ContactId == contactId).ToListAsync();
            var ids = links.Select(x => x.GroupId).ToHashSet();
            return (await c.Table<WhatsAppGroupRow>().Where(x => x.WorkspaceId == _workspace.WorkspaceId)
                .ToListAsync()).Where(x => ids.Contains(x.Id)).OrderBy(x => x.Name).ToList();
        }, cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<WhatsAppGroup?> GetByIdAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        var row = await _database.ReadAsync(c => c.FindAsync<WhatsAppGroupRow>(groupId), cancellationToken);
        return row?.WorkspaceId == _workspace.WorkspaceId ? Map(row) : null;
    }

    public async Task<WhatsAppGroup> SaveAsync(WhatsAppGroup group, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);
        await EnsureAsync(cancellationToken);
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(c =>
        {
            var existing = group.Id == Guid.Empty ? null : c.Find<WhatsAppGroupRow>(group.Id);
            if (existing is not null && existing.WorkspaceId != _workspace.WorkspaceId)
                throw new InvalidOperationException("Ce groupe n’appartient pas à l’espace de travail actif.");
            var duplicate = c.Table<WhatsAppGroupRow>().Where(x => x.WorkspaceId == _workspace.WorkspaceId)
                .ToList().FirstOrDefault(x => x.Id != group.Id && string.Equals(x.Name, group.Name, StringComparison.OrdinalIgnoreCase));
            if (duplicate is not null) throw new InvalidOperationException("Un groupe portant ce nom existe déjà dans cet espace de travail.");
            if (group.Id == Guid.Empty) group.Id = Guid.NewGuid();
            group.WorkspaceId = _workspace.WorkspaceId;
            group.CreatedAt = existing?.CreatedAt ?? (group.CreatedAt == default ? now : group.CreatedAt);
            group.UpdatedAt = now;
            var row = Map(group);
            if (existing is null) c.Insert(row); else c.Update(row);
        }, cancellationToken);
        return group;
    }

    public async Task SetContactsAsync(Guid groupId, IReadOnlyCollection<Guid> contactIds, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(c =>
        {
            var group = c.Find<WhatsAppGroupRow>(groupId);
            if (group is null || group.WorkspaceId != _workspace.WorkspaceId)
                throw new InvalidOperationException("Le groupe n’existe pas dans l’espace de travail actif.");
            HashSet<Guid> contacts = contactIds.Count == 0 ? [] : c.Table<ContactRow>()
                .Where(x => x.WorkspaceId == _workspace.WorkspaceId).ToList()
                .Where(x => contactIds.Contains(x.Id)).Select(x => x.Id).ToHashSet();
            if (contacts.Count != contactIds.Count)
                throw new InvalidOperationException("Un ou plusieurs contacts n’existent pas dans l’espace de travail actif.");
            var old = c.Table<ContactWhatsAppGroupRow>()
                .Where(x => x.WorkspaceId == _workspace.WorkspaceId && x.GroupId == groupId).ToList();
            foreach (var link in old) c.Delete<ContactWhatsAppGroupRow>(link.Id);
            foreach (var contactId in contactIds)
                c.Insert(new ContactWhatsAppGroupRow { Id = Guid.NewGuid(), WorkspaceId = _workspace.WorkspaceId,
                    GroupId = groupId, ContactId = contactId, CreatedAt = DateTime.UtcNow });
        }, cancellationToken);
    }

    public async Task AddContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(c =>
        {
            var group = c.Find<WhatsAppGroupRow>(groupId);
            if (group is null || group.WorkspaceId != _workspace.WorkspaceId)
                throw new InvalidOperationException("Le groupe n’existe pas dans l’espace de travail actif.");

            var contact = c.Find<ContactRow>(contactId);
            if (contact is null || contact.WorkspaceId != _workspace.WorkspaceId)
                throw new InvalidOperationException("Le contact n’existe pas dans l’espace de travail actif.");

            var existing = c.Table<ContactWhatsAppGroupRow>().ToList().FirstOrDefault(x =>
                x.WorkspaceId == _workspace.WorkspaceId && x.GroupId == groupId && x.ContactId == contactId);
            if (existing is null)
                c.Insert(new ContactWhatsAppGroupRow
                {
                    Id = Guid.NewGuid(), WorkspaceId = _workspace.WorkspaceId,
                    GroupId = groupId, ContactId = contactId, CreatedAt = DateTime.UtcNow
                });
        }, cancellationToken);
    }

    public async Task RemoveContactAsync(Guid groupId, Guid contactId, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(c =>
        {
            var group = c.Find<WhatsAppGroupRow>(groupId);
            if (group is null || group.WorkspaceId != _workspace.WorkspaceId)
                throw new InvalidOperationException("Le groupe n’existe pas dans l’espace de travail actif.");

            var links = c.Table<ContactWhatsAppGroupRow>().ToList().Where(x =>
                x.WorkspaceId == _workspace.WorkspaceId && x.GroupId == groupId && x.ContactId == contactId).ToList();
            foreach (var link in links)
                c.Delete<ContactWhatsAppGroupRow>(link.Id);
        }, cancellationToken);
    }

    public async Task DeleteAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        await EnsureAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(c =>
        {
            var group = c.Find<WhatsAppGroupRow>(groupId);
            if (group is null || group.WorkspaceId != _workspace.WorkspaceId) return;
            var links = c.Table<ContactWhatsAppGroupRow>()
                .Where(x => x.WorkspaceId == _workspace.WorkspaceId && x.GroupId == groupId).ToList();
            foreach (var link in links) c.Delete<ContactWhatsAppGroupRow>(link.Id);
            c.Delete<WhatsAppGroupRow>(groupId);
        }, cancellationToken);
    }

    private static WhatsAppGroup Map(WhatsAppGroupRow row) => new()
    {
        Id = row.Id, WorkspaceId = row.WorkspaceId, Name = row.Name, Description = row.Description,
        InviteUrl = row.InviteUrl, CreatedAt = row.CreatedAt, UpdatedAt = row.UpdatedAt
    };

    private static WhatsAppGroupRow Map(WhatsAppGroup group) => new()
    {
        Id = group.Id, WorkspaceId = group.WorkspaceId, Name = group.Name, Description = group.Description,
        InviteUrl = group.InviteUrl, CreatedAt = group.CreatedAt, UpdatedAt = group.UpdatedAt
    };
}
using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>Persists contact/tag relationships by stable IDs inside the caller's transaction.</summary>
internal static class ContactTagPersistence
{
    public static string NormalizeName(string name) => name.Trim().ToUpperInvariant();

    public static IReadOnlyList<WorkspaceTag> ReplaceForContact(
        SQLiteConnection connection,
        Guid workspaceId,
        Guid contactId,
        IEnumerable<string> requestedNames,
        DateTime now)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(requestedNames);
        if (workspaceId == Guid.Empty || contactId == Guid.Empty)
            throw new ArgumentException("Le Workspace et le contact sont requis pour affecter des tags.");

        var names = ClientTagInputOperations.ParseTags(System.Text.Json.JsonSerializer.Serialize(requestedNames));
        var workspaceTags = connection.Table<WorkspaceTagRow>()
            .Where(item => item.WorkspaceId == workspaceId)
            .ToList()
            .ToDictionary(item => item.NormalizedName, StringComparer.Ordinal);

        var resolved = new List<WorkspaceTag>(names.Count);
        foreach (var name in names)
        {
            var normalizedName = NormalizeName(name);
            if (!workspaceTags.TryGetValue(normalizedName, out var row))
            {
                var rowCount = workspaceTags.Count;
                row = new WorkspaceTagRow
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = workspaceId,
                    Name = name,
                    NormalizedName = normalizedName,
                    ColorIndex = rowCount % 10 + 1,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                connection.Insert(row);
                workspaceTags.Add(normalizedName, row);
            }

            resolved.Add(ToDomain(row));
        }

        connection.Execute(
            "DELETE FROM ClientTags WHERE WorkspaceId = ? AND ClientId = ?",
            workspaceId,
            contactId);
        for (var index = 0; index < resolved.Count; index++)
        {
            connection.Insert(new ClientTagRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                ClientId = contactId,
                TagId = resolved[index].Id,
                DisplayOrder = index
            });
        }

        return resolved;
    }

    public static IReadOnlyDictionary<Guid, IReadOnlyList<WorkspaceTag>> GetForContacts(
        SQLiteConnection connection,
        Guid workspaceId,
        IReadOnlyCollection<Guid> contactIds)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(contactIds);
        if (contactIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<WorkspaceTag>>();

        var ids = contactIds.ToHashSet();
        var links = connection.Table<ClientTagRow>()
            .Where(item => item.WorkspaceId == workspaceId)
            .ToList()
            .Where(item => ids.Contains(item.ClientId))
            .OrderBy(item => item.DisplayOrder)
            .ToArray();
        var tagIds = links.Select(item => item.TagId).ToHashSet();
        var definitions = connection.Table<WorkspaceTagRow>()
            .Where(item => item.WorkspaceId == workspaceId)
            .ToList()
            .Where(item => tagIds.Contains(item.Id))
            .ToDictionary(item => item.Id);

        return links
            .Where(link => definitions.ContainsKey(link.TagId))
            .GroupBy(link => link.ClientId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<WorkspaceTag>)group
                    .OrderBy(link => link.DisplayOrder)
                    .Select(link => ToDomain(definitions[link.TagId]))
                    .ToArray());
    }

    public static async Task<IReadOnlyDictionary<Guid, IReadOnlyList<WorkspaceTag>>> GetForContactsAsync(
        SQLiteAsyncConnection connection,
        Guid workspaceId,
        IReadOnlyCollection<Guid> contactIds)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(contactIds);
        if (contactIds.Count == 0)
            return new Dictionary<Guid, IReadOnlyList<WorkspaceTag>>();

        var ids = contactIds.ToHashSet();
        var links = (await connection.Table<ClientTagRow>()
                .Where(item => item.WorkspaceId == workspaceId)
                .ToListAsync())
            .Where(item => ids.Contains(item.ClientId))
            .OrderBy(item => item.DisplayOrder)
            .ToArray();
        var tagIds = links.Select(item => item.TagId).ToHashSet();
        var definitions = (await connection.Table<WorkspaceTagRow>()
                .Where(item => item.WorkspaceId == workspaceId)
                .ToListAsync())
            .Where(item => tagIds.Contains(item.Id))
            .ToDictionary(item => item.Id);

        return links
            .Where(link => definitions.ContainsKey(link.TagId))
            .GroupBy(link => link.ClientId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<WorkspaceTag>)group
                    .OrderBy(link => link.DisplayOrder)
                    .Select(link => ToDomain(definitions[link.TagId]))
                    .ToArray());
    }

    public static async Task<IReadOnlyList<WorkspaceTag>> GetForContactAsync(
        SQLiteAsyncConnection connection,
        Guid workspaceId,
        Guid contactId) =>
        (await GetForContactsAsync(connection, workspaceId, [contactId]))
        .GetValueOrDefault(contactId) ?? [];

    public static IReadOnlyList<WorkspaceTag> GetForContact(
        SQLiteConnection connection,
        Guid workspaceId,
        Guid contactId) =>
        GetForContacts(connection, workspaceId, [contactId]).GetValueOrDefault(contactId) ?? [];

    public static WorkspaceTag ToDomain(WorkspaceTagRow row) => new(
        row.Id,
        row.WorkspaceId,
        row.Name,
        row.ColorIndex,
        row.CreatedAt,
        row.UpdatedAt);
}

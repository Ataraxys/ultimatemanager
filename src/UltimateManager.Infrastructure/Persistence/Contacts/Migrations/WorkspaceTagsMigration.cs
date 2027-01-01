using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Contacts.Migrations;

/// <summary>
/// Introduces workspace-owned tag identities and GUID-based client assignments,
/// backfilling the existing JSON names without changing their legacy representation.
/// </summary>
internal sealed class WorkspaceTagsMigration : ISqliteMigration
{
    public int Version => 14;
    public string Name => "Workspace tag definitions and client assignments";

    public void Apply(SQLiteConnection connection)
    {
        connection.CreateTable<WorkspaceTagRow>();
        connection.CreateTable<ClientTagRow>();
        connection.Execute(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_WorkspaceTags_Workspace_NormalizedName " +
            "ON WorkspaceTags (WorkspaceId, NormalizedName)");
        connection.Execute(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_ClientTags_Workspace_Client_Tag " +
            "ON ClientTags (WorkspaceId, ClientId, TagId)");

        var clientsTableExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1;
        if (!clientsTableExists)
            return;

        var rows = connection.Table<ContactRow>()
            .ToList()
            .OrderBy(row => row.WorkspaceId)
            .ThenBy(row => row.Id)
            .ToArray();
        var tagsByIdentity = connection.Table<WorkspaceTagRow>()
            .ToList()
            .ToDictionary(
                row => (row.WorkspaceId, row.NormalizedName),
                row => row);
        var workspaceTagCounts = tagsByIdentity.Keys
            .GroupBy(key => key.WorkspaceId)
            .ToDictionary(group => group.Key, group => group.Count());

        foreach (var contact in rows)
        {
            if (contact.WorkspaceId == Guid.Empty)
                throw new InvalidOperationException("Un contact historique sans Workspace ne peut pas recevoir de tags.");

            var names = ClientTagInputOperations.ParseTags(contact.TagsJson);
            for (var displayOrder = 0; displayOrder < names.Count; displayOrder++)
            {
                var name = names[displayOrder];
                var normalizedName = ContactTagPersistence.NormalizeName(name);
                if (!tagsByIdentity.TryGetValue((contact.WorkspaceId, normalizedName), out var tag))
                {
                    var count = workspaceTagCounts.GetValueOrDefault(contact.WorkspaceId);
                    tag = new WorkspaceTagRow
                    {
                        Id = Guid.NewGuid(),
                        WorkspaceId = contact.WorkspaceId,
                        Name = name,
                        NormalizedName = normalizedName,
                        ColorIndex = count % 10 + 1,
                        CreatedAt = contact.CreatedAt == default ? DateTime.UtcNow : contact.CreatedAt,
                        UpdatedAt = contact.UpdatedAt == default ? DateTime.UtcNow : contact.UpdatedAt
                    };
                    connection.Insert(tag);
                    tagsByIdentity.Add((contact.WorkspaceId, normalizedName), tag);
                    workspaceTagCounts[contact.WorkspaceId] = count + 1;
                }

                connection.Insert(new ClientTagRow
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = contact.WorkspaceId,
                    ClientId = contact.Id,
                    TagId = tag.Id,
                    DisplayOrder = displayOrder
                });
            }
        }
    }

}

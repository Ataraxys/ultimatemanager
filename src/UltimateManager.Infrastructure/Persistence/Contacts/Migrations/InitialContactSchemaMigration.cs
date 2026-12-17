using SQLite;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Contacts.Migrations;

/// <summary>
/// Adopts and upgrades the legacy Clients table without renaming or dropping data.
/// </summary>
internal sealed class InitialContactSchemaMigration : ISqliteMigration
{
    private readonly IWorkspaceContext _workspaceContext;

    public InitialContactSchemaMigration(IWorkspaceContext workspaceContext) =>
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));

    public int Version => 1;
    public string Name => "Initial contact schema compatibility";

    public void Apply(SQLiteConnection connection)
    {
        var tableExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1;

        if (tableExists)
        {
            var columns = connection.GetTableInfo("Clients");
            if (columns.All(column => column.Name != nameof(ContactRow.WorkspaceId)))
                connection.Execute("ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''");

            if (columns.All(column => column.Name != nameof(ContactRow.Identity)))
                connection.Execute("ALTER TABLE Clients ADD COLUMN Identity TEXT NOT NULL DEFAULT ''");

            if (columns.All(column => column.Name != nameof(ContactRow.TagsJson)))
                connection.Execute("ALTER TABLE Clients ADD COLUMN TagsJson TEXT NOT NULL DEFAULT '[]'");

            connection.Execute(
                "UPDATE Clients SET Identity = TRIM(COALESCE(FirstName, '') || ' ' || COALESCE(LastName, '')) " +
                "WHERE Identity IS NULL OR Identity = ''");
        }

        connection.CreateTable<ContactRow>();
        connection.Execute(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty);
    }
}

using SQLite;
using UltimateManager.Infrastructure.Persistence.Models;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// Adds workspace columns introduced after the original local workspace schema.
/// </summary>
internal sealed class WorkspaceSchemaMigration : ISqliteMigration
{
    public int Version => 3;
    public string Name => "Workspace default template schema";

    public void Apply(SQLiteConnection connection)
    {
        var tableExists = connection.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Workspaces'") == 1;

        if (!tableExists)
        {
            connection.CreateTable<WorkspaceRow>();
            return;
        }

        if (connection.GetTableInfo("Workspaces")
            .All(column => column.Name != nameof(WorkspaceRow.DefaultTemplateId)))
        {
            connection.Execute(
                "ALTER TABLE Workspaces ADD COLUMN DefaultTemplateId TEXT NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000'");
        }

        connection.CreateTable<WorkspaceRow>();
    }
}

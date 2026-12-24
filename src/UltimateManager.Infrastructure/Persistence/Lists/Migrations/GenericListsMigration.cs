using SQLite;
using UltimateManager.Infrastructure.Persistence.Lists.Rows;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence.Lists.Migrations;

/// <summary>
/// Adds workspace-scoped list definitions, optional reusable list templates, and
/// idempotent source-occurrence links without changing existing dynamic-form tables.
/// </summary>
internal sealed class GenericListsMigration : ISqliteMigration
{
    public int Version => 10;
    public string Name => "Add generic lists, reusable list templates and source links";

    public void Apply(SQLiteConnection connection)
    {
        connection.CreateTable<ListDefinitionRow>();
        connection.CreateTable<ListTemplateRow>();
        connection.CreateTable<ListRecordSourceLinkRow>();

        connection.Execute(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_ListTemplates_Workspace_Name " +
            "ON ListTemplates (WorkspaceId, Name COLLATE NOCASE)");
        connection.Execute(
            "CREATE UNIQUE INDEX IF NOT EXISTS IX_ListRecordSourceLinks_Occurrence " +
            "ON ListRecordSourceLinks (WorkspaceId, ListDefinitionId, DataSourceKey, SourceOccurrenceId)");
        connection.Execute(
            "CREATE INDEX IF NOT EXISTS IX_ListRecordSourceLinks_Record " +
            "ON ListRecordSourceLinks (WorkspaceId, EntityRecordId)");
    }
}

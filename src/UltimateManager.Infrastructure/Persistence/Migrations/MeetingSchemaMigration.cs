using UltimateManager.Infrastructure.Persistence.Meetings;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// Creates the legacy-compatible Meetings table through the ordered schema history.
/// </summary>
internal sealed class MeetingSchemaMigration : ISqliteMigration
{
    public int Version => 5;
    public string Name => "Initial meeting persistence schema";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        connection.CreateTable<MeetingRow>();
    }
}

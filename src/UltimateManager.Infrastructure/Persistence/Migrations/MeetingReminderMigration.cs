using UltimateManager.Infrastructure.Persistence.Meetings;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// Adds optional per-meeting reminder preferences without changing existing appointments.
/// </summary>
internal sealed class MeetingReminderMigration : ISqliteMigration
{
    public int Version => 8;
    public string Name => "Add appointment reminder settings";

    public void Apply(SQLite.SQLiteConnection connection)
    {
        connection.Execute("ALTER TABLE Meetings ADD COLUMN ReminderEnabled INTEGER NOT NULL DEFAULT 0");
        connection.Execute("ALTER TABLE Meetings ADD COLUMN ReminderMinutesBefore INTEGER NOT NULL DEFAULT 15");
    }
}

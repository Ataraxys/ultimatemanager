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
        var columns = connection.GetTableInfo("Meetings")
            .Select(column => column.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // A fresh database creates the table from the current row model in migration 5,
        // while an upgraded database still needs these columns added here.
        if (!columns.Contains(nameof(MeetingRow.ReminderEnabled)))
            connection.Execute("ALTER TABLE Meetings ADD COLUMN ReminderEnabled INTEGER NOT NULL DEFAULT 0");

        if (!columns.Contains(nameof(MeetingRow.ReminderMinutesBefore)))
            connection.Execute("ALTER TABLE Meetings ADD COLUMN ReminderMinutesBefore INTEGER NOT NULL DEFAULT 15");
    }
}

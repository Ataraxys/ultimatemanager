using SQLite;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Entities;

namespace UltimateManager.SQLiteCoordinatorHarness;

public static class ActiveMeetingSchemaMigrationTests
{
    public static async Task LegacyMeetingsReceiveReminderColumnsAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "UltimateManagerMeetingMigrationTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "migration.db");
        var workspaceId = Guid.NewGuid();
        var meetingId = Guid.NewGuid();
        var startAt = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Unspecified);

        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        var workspace = new FixedWorkspaceContext(workspaceId);

        await database.ExecuteTransactionAsync(connection =>
        {
            connection.CreateTable<LegacyMeetingFixture>();
            connection.Insert(new LegacyMeetingFixture
            {
                Id = meetingId,
                WorkspaceId = workspaceId,
                StartAt = startAt,
                EndAt = startAt.AddHours(1),
                Title = "Rendez-vous historique",
                IsAllDay = false,
                Location = "Bruxelles",
                Notes = "À conserver",
                Status = UltimateManager.Domain.Meetings.MeetingStatus.Planned,
                CreatedAt = startAt.AddDays(-1),
                UpdatedAt = startAt.AddDays(-1)
            });
        });

        var service = new SqliteMeetingService(database, workspace);
        var migrated = await service.GetByIdAsync(meetingId);
        if (migrated is null)
            throw new InvalidOperationException("Le rendez-vous historique n'a pas été conservé après migration.");
        if (migrated.Title != "Rendez-vous historique" ||
            migrated.Location != "Bruxelles" ||
            migrated.Notes != "À conserver" ||
            migrated.StartAt != startAt ||
            migrated.EndAt != startAt.AddHours(1) ||
            migrated.WorkspaceId != workspaceId)
            throw new InvalidOperationException("La migration a modifié les données existantes du rendez-vous.");
        if (!migrated.ReminderEnabled || migrated.ReminderMinutesBefore != 15)
            throw new InvalidOperationException("Les préférences de rappel par défaut n'ont pas été ajoutées.");

        await service.GetByIdAsync(meetingId);
        var columns = await database.ReadAsync(connection => connection.GetTableInfoAsync("Meetings"));
        if (columns.Count(column => column.Name == nameof(MeetingRow.ReminderEnabled)) != 1 ||
            columns.Count(column => column.Name == nameof(MeetingRow.ReminderMinutesBefore)) != 1)
            throw new InvalidOperationException("La migration des colonnes de rappel n'est pas idempotente.");

        var migratedAgain = await service.GetByIdAsync(meetingId);
        if (migratedAgain?.ReminderEnabled != true || migratedAgain.ReminderMinutesBefore != 15)
            throw new InvalidOperationException("Les préférences de rappel ont changé après une seconde initialisation.");

        await database.DisposeAsync();
        Directory.Delete(root, recursive: true);
    }

    [Table("Meetings")]
    public sealed class LegacyMeetingFixture
    {
        [PrimaryKey] public Guid Id { get; set; }
        public Guid WorkspaceId { get; set; }
        public Guid? ContactId { get; set; }
        public DateTime StartAt { get; set; }
        public DateTime EndAt { get; set; }
        public string Title { get; set; } = string.Empty;
        public bool IsAllDay { get; set; }
        public string Location { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
        public UltimateManager.Domain.Meetings.MeetingStatus Status { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    private sealed class FixedWorkspaceContext(Guid workspaceId) : IWorkspaceContext
    {
        public Guid WorkspaceId { get; } = workspaceId;
        public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

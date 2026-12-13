using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.DynamicForms;

namespace UltimateManager.SQLiteCoordinatorHarness;

/// <summary>Verifies that independent schema initializers resume from partially applied additive changes.</summary>
public static class PartialSchemaRecoveryTests
{
    public static async Task PartiallyMigratedDynamicFormSchemaResumesAsync()
    {
        var root = CreateRoot();
        var databasePath = Path.Combine(root, "dynamic-partial.db3");
        var workspaceId = Guid.NewGuid();
        var privateTemplateId = Guid.NewGuid();
        var sharedTemplateId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        try
        {
            await database.ExecuteTransactionAsync(connection =>
            {
                // Simulate interruption after OwnerClientId and IsReusable were added,
                // but before IsSystem and the initializer's remaining work.
                connection.Execute(
                    "CREATE TABLE EntityTemplates (Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL, " +
                    "Name TEXT NOT NULL, EntityType TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL, " +
                    "OwnerClientId TEXT NULL, IsReusable INTEGER NOT NULL DEFAULT 1);");
                connection.Execute(
                    "INSERT INTO EntityTemplates (Id, WorkspaceId, Name, EntityType, CreatedAt, UpdatedAt, OwnerClientId, IsReusable) " +
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?);",
                    privateTemplateId.ToString("D"), workspaceId.ToString("D"), "Fiche client", "Client", now, now, null, 0);
                connection.Execute(
                    "INSERT INTO EntityTemplates (Id, WorkspaceId, Name, EntityType, CreatedAt, UpdatedAt, OwnerClientId, IsReusable) " +
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?);",
                    sharedTemplateId.ToString("D"), workspaceId.ToString("D"), "Modèle partagé", "Client", now, now, null, 1);
            });

            var initializer = new SqliteDynamicFormSchemaInitializer(database, new WorkspaceContext(workspaceId));
            await initializer.EnsureInitializedAsync();
            await initializer.EnsureInitializedAsync();

            var state = await database.ReadAsync(async connection => new
            {
                Columns = await connection.GetTableInfoAsync("EntityTemplates"),
                Private = await connection.ExecuteScalarAsync<int>(
                    "SELECT IsReusable FROM EntityTemplates WHERE Id = ?", privateTemplateId.ToString("D")),
                Shared = await connection.ExecuteScalarAsync<int>(
                    "SELECT IsReusable FROM EntityTemplates WHERE Id = ?", sharedTemplateId.ToString("D"))
            });
            Assert(state.Columns.Any(column => column.Name == "IsSystem"), "La colonne IsSystem manquante doit être ajoutée.");
            Assert(state.Private == 0, "Le modèle privé doit rester non réutilisable.");
            Assert(state.Shared == 1, "Le modèle partagé doit rester réutilisable.");
        }
        finally
        {
            await database.DisposeAsync();
            DeleteRoot(root);
        }
    }

    public static async Task PartiallyMigratedMeetingSchemaResumesAsync()
    {
        var root = CreateRoot();
        var databasePath = Path.Combine(root, "meeting-partial.db3");
        var workspaceId = Guid.NewGuid();
        var meetingId = Guid.NewGuid();
        var contactId = Guid.NewGuid();
        var now = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Unspecified);
        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        try
        {
            await database.ExecuteTransactionAsync(connection =>
            {
                // Simulate interruption after ReminderEnabled exists but before
                // ReminderMinutesBefore was added.
                connection.Execute(
                    "CREATE TABLE Meetings (Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL, ContactId TEXT NULL, " +
                    "Title TEXT NOT NULL, StartAt TEXT NOT NULL, EndAt TEXT NOT NULL, Location TEXT NOT NULL, Notes TEXT NOT NULL, " +
                    "Status INTEGER NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL, ReminderEnabled INTEGER NOT NULL DEFAULT 1);");
                connection.Execute(
                    "INSERT INTO Meetings (Id, WorkspaceId, ContactId, Title, StartAt, EndAt, Location, Notes, Status, CreatedAt, UpdatedAt, ReminderEnabled) " +
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);",
                    meetingId.ToString("D"), workspaceId.ToString("D"), contactId.ToString("D"), "Rendez-vous historique",
                    now, now.AddHours(1), "Bruxelles", "À préserver", 0, now, now, 0);
            });

            var meetings = new SqliteMeetingService(database, new WorkspaceContext(workspaceId));
            var loaded = await meetings.GetByIdAsync(meetingId);
            Assert(loaded is not null, "Le rendez-vous historique doit rester lisible.");
            Assert(loaded!.Title == "Rendez-vous historique" && loaded.Notes == "À préserver",
                "Les données existantes du rendez-vous doivent être conservées.");
            Assert(!loaded.ReminderEnabled, "La préférence de rappel existante doit être conservée.");
            Assert(loaded.ReminderMinutesBefore == 15, "La colonne de délai manquante doit recevoir sa valeur par défaut.");

            await meetings.GetByIdAsync(meetingId);
            var delay = await database.ReadAsync(connection => connection.ExecuteScalarAsync<int>(
                "SELECT ReminderMinutesBefore FROM Meetings WHERE Id = ?", meetingId.ToString("D")));
            Assert(delay == 15, "La reprise doit être idempotente.");
        }
        finally
        {
            await database.DisposeAsync();
            DeleteRoot(root);
        }
    }

    private static string CreateRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), "UltimateManagerPartialSchemaTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void DeleteRoot(string path)
    {
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class WorkspaceContext(Guid workspaceId) : IWorkspaceContext
    {
        public Guid WorkspaceId { get; } = workspaceId;
        public Task EnsureInitializedAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

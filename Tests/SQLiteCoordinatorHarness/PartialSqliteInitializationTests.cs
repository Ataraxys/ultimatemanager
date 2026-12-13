using UltimateManager.Application.Backups;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Domain.Clients;

namespace UltimateManager.SQLiteCoordinatorHarness;

/// <summary>
/// Exercises recovery from a process interruption between additive client-schema steps.
/// </summary>
public static class PartialSqliteInitializationTests
{
    public static async Task PartiallyMigratedClientSchemaResumesWithoutLosingDataAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "UltimateManagerPartialSchemaTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "partial-client.db3");
        var workspaceId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);

        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        try
        {
            await database.ExecuteTransactionAsync(connection =>
            {
                // Simulate interruption after WorkspaceId and TagsJson were added,
                // but before Identity was added and backfilled.
                connection.Execute(
                    "CREATE TABLE Clients (Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL DEFAULT '', " +
                    "FirstName TEXT NOT NULL, LastName TEXT NOT NULL, TagsJson TEXT NOT NULL DEFAULT '[]', " +
                    "PhoneNumber TEXT NOT NULL, Email TEXT NULL, Address TEXT NOT NULL, PostalCode TEXT NOT NULL, " +
                    "City TEXT NOT NULL, Country TEXT NOT NULL, Latitude REAL NULL, Longitude REAL NULL, " +
                    "Comment TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO Clients (Id, WorkspaceId, FirstName, LastName, TagsJson, PhoneNumber, Email, Address, " +
                    "PostalCode, City, Country, Comment, CreatedAt, UpdatedAt) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);",
                    clientId.ToString("D"), workspaceId.ToString("D"), "Ada", "Lovelace", "[\\"vip\\"]",
                    "0102030405", "ada@example.test", "Rue historique", "1000", "Bruxelles", "Belgique",
                    "Donnée à préserver", createdAt, createdAt);
            });

            var service = new SqliteClientService(database, new WorkspaceContext(workspaceId), new NoOpAutomaticBackup());
            var client = await service.GetByIdAsync(clientId);
            Assert(client is not null, "Le contact historique doit rester lisible après reprise.");
            Assert(client!.WorkspaceId == workspaceId, "Le WorkspaceId déjà présent ne doit pas être remplacé.");
            Assert(client.Identity == "Ada Lovelace", "L'identité manquante doit être reconstruite.");
            Assert(client.TagsJson == "[\\"vip\\"]", "Les tags existants doivent être conservés.");
            Assert(client.Comment == "Donnée à préserver", "Les autres données du contact doivent être conservées.");

            var columns = await database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"));
            Assert(columns.Any(column => column.Name == "Identity"), "La colonne Identity doit être ajoutée.");
            Assert(columns.Any(column => column.Name == "WorkspaceId"), "La colonne WorkspaceId existante doit rester présente.");

            await service.GetAllAsync();
            var identity = await database.ReadAsync(connection =>
                connection.ExecuteScalarAsync<string>("SELECT Identity FROM Clients WHERE Id = ?", clientId.ToString("D")));
            Assert(identity == "Ada Lovelace", "Un second passage doit conserver le backfill déjà réalisé.");
        }
        finally
        {
            await database.DisposeAsync();
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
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

    private sealed class NoOpAutomaticBackup : IAutomaticBackupService
    {
        public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}

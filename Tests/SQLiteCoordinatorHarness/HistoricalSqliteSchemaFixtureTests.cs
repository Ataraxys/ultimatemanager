using SQLite;
using UltimateManager.Application.Backups;
using UltimateManager.Application.Meetings;
using UltimateManager.Application.Workspaces;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.DynamicForms;
using UltimateManager.Infrastructure.Persistence.Entities.DynamicForms;

namespace UltimateManager.SQLiteCoordinatorHarness;

/// <summary>
/// Reconstructs a pre-centralized SQLite generation from the additive migrations
/// retained in the original persistence adapters. This is a compatibility fixture,
/// not a claim that every released database had this exact schema.
/// </summary>
public static class HistoricalSqliteSchemaFixtureTests
{
    public static async Task ReconstructedLegacyGenerationMigratesWithoutLosingDataAsync()
    {
        var root = Path.Combine(Path.GetTempPath(), "UltimateManagerHistoricalSchemaTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var databasePath = Path.Combine(root, "legacy-generation.db");
        var workspaceId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var templateId = Guid.NewGuid();
        var blockId = Guid.NewGuid();
        var fieldId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var blockInstanceId = Guid.NewGuid();
        var fieldValueId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc);
        var expectedValue = "\"legacy-value\"";

        await using var database = new SQLiteDatabaseCoordinator(databasePath);
        try
        {
            await database.ExecuteTransactionAsync(connection =>
            {
                connection.Execute("CREATE TABLE Workspaces (Id TEXT NOT NULL PRIMARY KEY, Name TEXT NOT NULL, CreatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO Workspaces (Id, Name, CreatedAt) VALUES (?, ?, ?);",
                    workspaceId.ToString("D"), "Espace historique", createdAt);

                connection.Execute(
                    "CREATE TABLE Clients (Id TEXT NOT NULL PRIMARY KEY, FirstName TEXT NOT NULL, LastName TEXT NOT NULL, " +
                    "PhoneNumber TEXT NOT NULL, Email TEXT NULL, Address TEXT NOT NULL, PostalCode TEXT NOT NULL, City TEXT NOT NULL, " +
                    "Country TEXT NOT NULL, Latitude REAL NULL, Longitude REAL NULL, Comment TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO Clients (Id, FirstName, LastName, PhoneNumber, Email, Address, PostalCode, City, Country, Latitude, Longitude, Comment, CreatedAt, UpdatedAt) " +
                    "VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?);",
                    clientId.ToString("D"), "Ada", "Lovelace", "0102030405", "ada@example.test", "Rue historique", "1000",
                    "Bruxelles", "Belgique", null, null, "À préserver", createdAt, createdAt);

                connection.Execute(
                    "CREATE TABLE EntityTemplates (Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL, Name TEXT NOT NULL, " +
                    "EntityType TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO EntityTemplates (Id, WorkspaceId, Name, EntityType, CreatedAt, UpdatedAt) VALUES (?, ?, ?, ?, ?, ?);",
                    templateId.ToString("D"), workspaceId.ToString("D"), $"Fiche de {clientId:N}", "Client", createdAt, createdAt);

                connection.Execute(
                    "CREATE TABLE BlockDefinitions (Id TEXT NOT NULL PRIMARY KEY, TemplateId TEXT NOT NULL, Name TEXT NOT NULL, DisplayOrder INTEGER NOT NULL);");
                connection.Execute(
                    "INSERT INTO BlockDefinitions (Id, TemplateId, Name, DisplayOrder) VALUES (?, ?, ?, ?);",
                    blockId.ToString("D"), templateId.ToString("D"), "Coordonnées", 0);

                connection.Execute(
                    "CREATE TABLE FieldDefinitions (Id TEXT NOT NULL PRIMARY KEY, BlockDefinitionId TEXT NOT NULL, Label TEXT NOT NULL, " +
                    "FieldType INTEGER NOT NULL, DisplayOrder INTEGER NOT NULL, IsRequired INTEGER NOT NULL, OptionsJson TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO FieldDefinitions (Id, BlockDefinitionId, Label, FieldType, DisplayOrder, IsRequired, OptionsJson) VALUES (?, ?, ?, ?, ?, ?, ?);",
                    fieldId.ToString("D"), blockId.ToString("D"), "Note historique", 0, 0, 0, "[]");

                connection.Execute(
                    "CREATE TABLE EntityRecords (Id TEXT NOT NULL PRIMARY KEY, WorkspaceId TEXT NOT NULL, TemplateId TEXT NOT NULL, " +
                    "ExternalEntityId TEXT NOT NULL, EntityType TEXT NOT NULL, CreatedAt TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO EntityRecords (Id, WorkspaceId, TemplateId, ExternalEntityId, EntityType, CreatedAt, UpdatedAt) VALUES (?, ?, ?, ?, ?, ?, ?);",
                    recordId.ToString("D"), workspaceId.ToString("D"), templateId.ToString("D"), clientId.ToString("D"), "Client", createdAt, createdAt);

                connection.Execute(
                    "CREATE TABLE BlockInstances (Id TEXT NOT NULL PRIMARY KEY, EntityRecordId TEXT NOT NULL, BlockDefinitionId TEXT NOT NULL, Name TEXT NOT NULL, DisplayOrder INTEGER NOT NULL);");
                connection.Execute(
                    "INSERT INTO BlockInstances (Id, EntityRecordId, BlockDefinitionId, Name, DisplayOrder) VALUES (?, ?, ?, ?, ?);",
                    blockInstanceId.ToString("D"), recordId.ToString("D"), blockId.ToString("D"), "Coordonnées", 0);

                connection.Execute(
                    "CREATE TABLE FieldValues (Id TEXT NOT NULL PRIMARY KEY, EntityRecordId TEXT NOT NULL, FieldDefinitionId TEXT NOT NULL, ValueJson TEXT NOT NULL, UpdatedAt TEXT NOT NULL);");
                connection.Execute(
                    "INSERT INTO FieldValues (Id, EntityRecordId, FieldDefinitionId, ValueJson, UpdatedAt) VALUES (?, ?, ?, ?, ?);",
                    fieldValueId.ToString("D"), recordId.ToString("D"), fieldId.ToString("D"), expectedValue, createdAt);
            });

            var settings = new FixtureWorkspaceSettings(workspaceId);
            var workspace = new LocalWorkspaceContext(database, settings);
            await workspace.EnsureInitializedAsync();

            var clients = new SqliteClientService(database, workspace, new NoOpAutomaticBackupService());
            var client = await clients.GetByIdAsync(clientId);
            if (client is null || client.WorkspaceId != workspaceId ||
                client.Identity != "Ada Lovelace" || client.TagsJson != "[]")
                throw new InvalidOperationException("La migration Client n'a pas conservé les données ou recalculé Identity/TagsJson.");

            var dynamicForms = new SqliteDynamicFormSchemaInitializer(database, workspace);
            await dynamicForms.EnsureInitializedAsync();

            var meetings = new SqliteMeetingService(database, workspace);
            await meetings.GetBetweenAsync(createdAt, createdAt.AddDays(1));

            var migrated = await database.ReadAsync(async connection => new
            {
                WorkspaceHasDefaultTemplate = (await connection.GetTableInfoAsync("Workspaces"))
                    .Any(column => column.Name == "DefaultTemplateId"),
                ClientColumns = await connection.GetTableInfoAsync("Clients"),
                TemplateColumns = await connection.GetTableInfoAsync("EntityTemplates"),
                FieldColumns = await connection.GetTableInfoAsync("FieldDefinitions"),
                MeetingColumns = await connection.GetTableInfoAsync("Meetings"),
                ClientData = (await connection.QueryAsync<ClientAssertion>(
                    "SELECT FirstName, LastName, Identity, TagsJson, Comment, CAST(WorkspaceId AS TEXT) AS WorkspaceId FROM Clients WHERE Id = ?",
                    clientId.ToString("D"))).Single(),
                TemplateData = (await connection.QueryAsync<TemplateAssertion>(
                    "SELECT CAST(OwnerClientId AS TEXT) AS OwnerClientId, IsReusable, IsSystem FROM EntityTemplates WHERE Id = ?",
                    templateId.ToString("D"))).Single(),
                FieldData = (await connection.QueryAsync<FieldAssertion>(
                    "SELECT CAST(LogicalId AS TEXT) AS LogicalId FROM FieldDefinitions WHERE Id = ?",
                    fieldId.ToString("D"))).Single(),
                RecordValue = await connection.ExecuteScalarAsync<string>(
                    "SELECT ValueJson FROM FieldValues WHERE Id = ?", fieldValueId.ToString("D")),
                RecordCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM EntityRecords WHERE Id = ?", recordId.ToString("D")),
                BlockCount = await connection.ExecuteScalarAsync<int>(
                    "SELECT COUNT(*) FROM BlockInstances WHERE Id = ?", blockInstanceId.ToString("D"))
            });

            if (!migrated.WorkspaceHasDefaultTemplate ||
                !migrated.ClientColumns.Any(column => column.Name == "WorkspaceId") ||
                !migrated.ClientColumns.Any(column => column.Name == "Identity") ||
                !migrated.ClientColumns.Any(column => column.Name == "TagsJson"))
                throw new InvalidOperationException("Le schéma Workspace/Clients n'a pas atteint les colonnes attendues.");

            if (!migrated.TemplateColumns.Any(column => column.Name == "OwnerClientId") ||
                !migrated.TemplateColumns.Any(column => column.Name == "IsReusable") ||
                !migrated.TemplateColumns.Any(column => column.Name == "IsSystem") ||
                !migrated.FieldColumns.Any(column => column.Name == "LogicalId") ||
                !migrated.MeetingColumns.Any(column => column.Name == "ReminderEnabled") ||
                !migrated.MeetingColumns.Any(column => column.Name == "ReminderMinutesBefore"))
                throw new InvalidOperationException("Le schéma DynamicForms/Meetings n'a pas atteint les colonnes attendues.");

            if (migrated.ClientData.FirstName != "Ada" || migrated.ClientData.LastName != "Lovelace" ||
                migrated.ClientData.Identity != "Ada Lovelace" || migrated.ClientData.Comment != "À préserver" ||
                migrated.ClientData.WorkspaceId != workspaceId.ToString("D"))
                throw new InvalidOperationException("Les données du contact ont été altérées par la migration.");

            if (!Guid.TryParse(migrated.TemplateData.OwnerClientId, out var ownerId) || ownerId != clientId ||
                migrated.TemplateData.IsReusable != 0 || migrated.TemplateData.IsSystem != 0)
                throw new InvalidOperationException("La propriété historique du modèle privé n'a pas été restaurée.");

            if (!Guid.TryParse(migrated.FieldData.LogicalId, out var logicalId) || logicalId != fieldId)
                throw new InvalidOperationException("LogicalId n'a pas été initialisé à partir de l'identifiant historique.");
            if (migrated.RecordValue != expectedValue || migrated.RecordCount != 1 || migrated.BlockCount != 1)
                throw new InvalidOperationException("Les enregistrements et valeurs DynamicForms n'ont pas été conservés.");

            // A second pass must not alter either the schema or the preserved data.
            await workspace.EnsureInitializedAsync();
            await clients.GetByIdAsync(clientId);
            await dynamicForms.EnsureInitializedAsync();
            await meetings.GetBetweenAsync(createdAt, createdAt.AddDays(1));
            var valueAfterSecondPass = await database.ReadAsync(connection =>
                connection.ExecuteScalarAsync<string>("SELECT ValueJson FROM FieldValues WHERE Id = ?", fieldValueId.ToString("D")));
            if (valueAfterSecondPass != expectedValue)
                throw new InvalidOperationException("La seconde initialisation a modifié les données historiques.");
        }
        finally
        {
            await database.DisposeAsync();
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }

    private sealed class FixtureWorkspaceSettings(Guid? activeWorkspaceId) : IWorkspaceSettings
    {
        private Guid? _activeWorkspaceId = activeWorkspaceId;
        public Guid? GetActiveWorkspaceId() => _activeWorkspaceId;
        public void SetActiveWorkspaceId(Guid workspaceId) => _activeWorkspaceId = workspaceId;
    }

    private sealed class NoOpAutomaticBackupService : IAutomaticBackupService
    {
        public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class ClientAssertion
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Identity { get; set; } = string.Empty;
        public string TagsJson { get; set; } = string.Empty;
        public string Comment { get; set; } = string.Empty;
        public string WorkspaceId { get; set; } = string.Empty;
    }

    private sealed class TemplateAssertion
    {
        public string? OwnerClientId { get; set; }
        public int IsReusable { get; set; }
        public int IsSystem { get; set; }
    }

    private sealed class FieldAssertion
    {
        public string LogicalId { get; set; } = string.Empty;
    }
}

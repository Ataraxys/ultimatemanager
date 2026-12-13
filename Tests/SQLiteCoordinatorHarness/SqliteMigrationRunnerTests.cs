using SQLite;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.SQLiteCoordinatorHarness;

public static class SqliteMigrationRunnerTests
{
    public static async Task RunnerIsAtomicAndRejectsUnknownLegacySchemasAsync()
    {
        await VerifySuccessfulVersioningAndIdempotenceAsync();
        await VerifyFailureRollsBackSchemaAndVersionAsync();
        await VerifyUnversionedLegacyDatabaseIsRejectedAsync();
        await VerifyFutureSchemaVersionIsRejectedAsync();
        await VerifyMissingMigrationDoesNotAdvanceVersionAsync();
        await VerifyRegistryGapIsRejectedForAlreadyVersionedDatabaseAsync();
    }

    private static async Task VerifySuccessfulVersioningAndIdempotenceAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        var runner = new SqliteMigrationRunner(database,
        [
            new TestMigration(1, connection => connection.Execute(
                "CREATE TABLE MigrationOne (Id INTEGER PRIMARY KEY);")),
            new TestMigration(2, connection => connection.Execute(
                "CREATE TABLE MigrationTwo (Id INTEGER PRIMARY KEY);"))
        ]);

        await runner.ApplyPendingAsync();
        await runner.ApplyPendingAsync();

        var state = await database.ReadAsync(async connection => (
            Version: await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"),
            FirstTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MigrationOne';"),
            SecondTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MigrationTwo';")));
        if (state.Version != 2 || state.FirstTable != 1 || state.SecondTable != 1)
            throw new InvalidOperationException("Le runner n'a pas appliqué les migrations dans l'ordre ou n'est pas idempotent.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task VerifyFailureRollsBackSchemaAndVersionAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        var runner = new SqliteMigrationRunner(database,
        [
            new TestMigration(1, connection => connection.Execute(
                "CREATE TABLE MustRollbackOne (Id INTEGER PRIMARY KEY);")),
            new TestMigration(2, connection =>
            {
                connection.Execute("CREATE TABLE MustRollbackTwo (Id INTEGER PRIMARY KEY);");
                throw new InvalidOperationException("Échec de migration simulé.");
            })
        ]);

        await ExpectFailureAsync(() => runner.ApplyPendingAsync(), "L'échec d'une migration doit être propagé.");
        var state = await database.ReadAsync(async connection => (
            Version: await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"),
            FirstTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MustRollbackOne';"),
            SecondTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MustRollbackTwo';")));
        if (state.Version != 0 || state.FirstTable != 0 || state.SecondTable != 0)
            throw new InvalidOperationException("Une migration en échec a laissé un schéma ou une version partiellement appliqué.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task VerifyUnversionedLegacyDatabaseIsRejectedAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        await database.ExecuteTransactionAsync(connection =>
            connection.Execute("CREATE TABLE Clients (Id TEXT PRIMARY KEY);"));

        var runner = new SqliteMigrationRunner(database,
        [
            new TestMigration(1, connection => connection.Execute(
                "CREATE TABLE MustNotRun (Id INTEGER PRIMARY KEY);"))
        ]);
        await ExpectFailureAsync(() => runner.ApplyPendingAsync(),
            "Une base historique non versionnée doit être refusée sans classification.");
        var state = await database.ReadAsync(async connection => (
            Version: await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"),
            LegacyTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients';"),
            NewTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'MustNotRun';")));
        if (state.Version != 0 || state.LegacyTable != 1 || state.NewTable != 0)
            throw new InvalidOperationException("Le refus d'une base historique a modifié son schéma ou ses données.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task VerifyFutureSchemaVersionIsRejectedAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        await database.ExecuteTransactionAsync(connection =>
            connection.Execute("PRAGMA user_version = 9;"));

        var runner = new SqliteMigrationRunner(database,
        [
            new TestMigration(1, connection => connection.Execute(
                "CREATE TABLE OlderMigration (Id INTEGER PRIMARY KEY);"))
        ]);
        await ExpectFailureAsync(() => runner.ApplyPendingAsync(),
            "Une base créée par une version plus récente doit être refusée.");
        var version = await database.ReadAsync(async connection => await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"));
        if (version != 9)
            throw new InvalidOperationException("La version de schéma future a été modifiée.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task VerifyMissingMigrationDoesNotAdvanceVersionAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        var rejected = false;
        try
        {
            _ = new SqliteMigrationRunner(database,
            [
                new TestMigration(1, connection => connection.Execute(
                    "CREATE TABLE BeforeGap (Id INTEGER PRIMARY KEY);")),
                new TestMigration(3, connection => connection.Execute(
                    "CREATE TABLE AfterGap (Id INTEGER PRIMARY KEY);"))
            ]);
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        var state = await database.ReadAsync(async connection => (
            Version: await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"),
            FirstTable: await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'BeforeGap';")));
        if (!rejected || state.Version != 0 || state.FirstTable != 0)
            throw new InvalidOperationException("Le registre incomplet n'a pas été refusé avant toute écriture.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task VerifyRegistryGapIsRejectedForAlreadyVersionedDatabaseAsync()
    {
        var path = CreateDatabasePath();
        await using var database = new SQLiteDatabaseCoordinator(path);
        await database.ExecuteTransactionAsync(connection => connection.Execute("PRAGMA user_version = 2;"));

        var rejected = false;
        try
        {
            _ = new SqliteMigrationRunner(database,
            [
                new TestMigration(3, connection => connection.Execute(
                    "CREATE TABLE MigrationThree (Id INTEGER PRIMARY KEY);"))
            ]);
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        var version = await database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("PRAGMA user_version;"));
        if (!rejected || version != 2)
            throw new InvalidOperationException(
                "Le registre incomplet a été accepté alors que la base déclarait déjà une version antérieure.");

        await database.DisposeAsync();
        DeleteDatabaseFiles(path);
    }

    private static async Task ExpectFailureAsync(Func<Task> operation, string message)
    {
        try
        {
            await operation();
        }
        catch (InvalidOperationException)
        {
            return;
        }

        throw new InvalidOperationException(message);
    }

    private static string CreateDatabasePath()
    {
        var directory = Path.Combine(Path.GetTempPath(), "UltimateManagerMigrationRunnerTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, "runner.db");
    }

    private static void DeleteDatabaseFiles(string databasePath)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (directory is not null && Directory.Exists(directory))
            Directory.Delete(directory, recursive: true);
    }

    private sealed class TestMigration(int version, Action<SQLiteConnection> apply) : ISqliteMigration
    {
        public int Version { get; } = version;
        public void Up(SQLiteConnection connection) => apply(connection);
    }
}

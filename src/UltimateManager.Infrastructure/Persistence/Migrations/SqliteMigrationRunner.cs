namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// Applies explicitly registered SQLite migrations atomically.
/// Existing unversioned databases are deliberately rejected until a verified
/// legacy-schema baseline has been classified; the runner never guesses their version.
/// </summary>
public sealed class SqliteMigrationRunner
{
    private readonly ISqliteDatabase _database;
    private readonly IReadOnlyDictionary<int, ISqliteMigration> _migrations;

    public SqliteMigrationRunner(
        ISqliteDatabase database,
        IEnumerable<ISqliteMigration> migrations)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        ArgumentNullException.ThrowIfNull(migrations);

        var registered = migrations.ToArray();
        if (registered.Any(migration => migration is null))
            throw new ArgumentException("La liste des migrations ne peut pas contenir de valeur nulle.", nameof(migrations));

        var ordered = registered.OrderBy(migration => migration.Version).ToArray();
        if (ordered.Any(migration => migration.Version <= 0))
            throw new ArgumentException("Les versions de migration doivent être strictement positives.", nameof(migrations));
        if (ordered.Select(migration => migration.Version).Distinct().Count() != ordered.Length)
            throw new ArgumentException("Chaque version de migration doit être unique.", nameof(migrations));

        // Validate the complete registry, not only the pending suffix. Otherwise a
        // database already marked as version N could silently skip missing historical
        // migration definitions and accept an incomplete migration catalog.
        for (var index = 0; index < ordered.Length; index++)
        {
            var expectedVersion = index + 1;
            if (ordered[index].Version != expectedVersion)
            {
                throw new ArgumentException(
                    $"La séquence des migrations SQLite est incomplète : version {expectedVersion} absente.",
                    nameof(migrations));
            }
        }

        _migrations = ordered.ToDictionary(migration => migration.Version);
    }

    /// <summary>
    /// Applies every missing migration in one SQLite transaction.
    /// The schema version and each migration's changes commit or roll back together.
    /// </summary>
    public Task ApplyPendingAsync(CancellationToken cancellationToken = default)
    {
        return _database.ExecuteTransactionAsync(connection =>
        {
            var currentVersion = connection.ExecuteScalar<int>("PRAGMA user_version;");
            if (currentVersion < 0)
                throw new InvalidOperationException("La version de schéma SQLite est invalide.");

            var applicationTableCount = connection.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM sqlite_master " +
                "WHERE type = 'table' AND name NOT LIKE 'sqlite_%';");

            if (currentVersion == 0 && applicationTableCount > 0)
            {
                throw new InvalidOperationException(
                    "Cette base SQLite contient déjà des tables mais n'a pas de version de schéma. " +
                    "La migration automatique est bloquée tant que son schéma historique n'a pas été identifié.");
            }

            var latestKnownVersion = _migrations.Count == 0 ? 0 : _migrations.Keys.Max();
            if (currentVersion > latestKnownVersion)
            {
                throw new InvalidOperationException(
                    $"La base SQLite est en version {currentVersion}, supérieure à la version connue {latestKnownVersion}.");
            }

            for (var nextVersion = currentVersion + 1; nextVersion <= latestKnownVersion; nextVersion++)
            {
                if (!_migrations.TryGetValue(nextVersion, out var migration))
                {
                    throw new InvalidOperationException(
                        $"La migration SQLite version {nextVersion} est manquante; aucune version ne sera avancée.");
                }

                migration.Up(connection);
                connection.Execute($"PRAGMA user_version = {nextVersion};");
            }
        }, cancellationToken);
    }
}

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// Applies ordered SQLite migrations and records each version in the same transaction
/// as its schema changes. Unknown future versions fail closed.
/// </summary>
public sealed class SqliteMigrationRunner
{
    private readonly ISqliteDatabase _database;
    private readonly IReadOnlyList<ISqliteMigration> _migrations;
    private readonly Lazy<Task> _initializationTask;

    public SqliteMigrationRunner(ISqliteDatabase database, IEnumerable<ISqliteMigration> migrations)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        ArgumentNullException.ThrowIfNull(migrations);
        // Validate the materialized input before sorting: OrderBy evaluates its
        // key selector eagerly, so sorting first would turn a null entry into an
        // accidental NullReferenceException instead of the documented argument error.
        var migrationList = migrations.ToList();
        if (migrationList.Any(item => item is null))
        {
            throw new ArgumentException("Le catalogue de migrations ne peut pas contenir d'entrée nulle.", nameof(migrations));
        }

        _migrations = migrationList.OrderBy(item => item.Version).ToList();
        if (_migrations.Any(item => item.Version <= 0) ||
            !_migrations.Select(item => item.Version).SequenceEqual(
                Enumerable.Range(1, _migrations.Count)) ||
            _migrations.Any(item => string.IsNullOrWhiteSpace(item.Name)) ||
            _migrations.Select(item => item.Name).Distinct(StringComparer.Ordinal).Count() != _migrations.Count)
        {
            throw new ArgumentException(
                "Les migrations doivent avoir des versions contiguës à partir de 1 et des noms non vides et uniques.",
                nameof(migrations));
        }

        _initializationTask = new Lazy<Task>(ApplyMigrationsAsync, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public async Task EnsureAppliedAsync(CancellationToken cancellationToken = default)
    {
        await _database.InitializeAsync(cancellationToken);
        await _initializationTask.Value.WaitAsync(cancellationToken);
    }

    private Task ApplyMigrationsAsync() => _database.ExecuteTransactionAsync(connection =>
    {
        connection.CreateTable<SqliteSchemaMigrationRow>();
        var applied = connection.Table<SqliteSchemaMigrationRow>().ToList();
        var knownMigrations = _migrations.ToDictionary(item => item.Version);
        var appliedByVersion = applied.ToDictionary(item => item.Version);
        var currentVersion = applied.Count == 0 ? 0 : applied.Max(item => item.Version);

        for (var version = 1; version <= currentVersion; version++)
        {
            if (!knownMigrations.TryGetValue(version, out var known) ||
                !appliedByVersion.TryGetValue(version, out var recorded) ||
                !string.Equals(known.Name, recorded.Name, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "L’historique des migrations est incomplet ou incompatible avec cette version de l’application.");
            }
        }

        if (applied.Any(item => !knownMigrations.ContainsKey(item.Version)))
        {
            throw new InvalidOperationException(
                "La base contient une version de migration inconnue de cette version de l’application.");
        }

        foreach (var migration in _migrations)
        {
            if (migration.Version <= currentVersion)
                continue;

            if (migration.Version != currentVersion + 1)
            {
                throw new InvalidOperationException(
                    "La séquence des migrations contient un numéro manquant.");
            }

            migration.Apply(connection);
            currentVersion = migration.Version;
            connection.Insert(new SqliteSchemaMigrationRow
            {
                Version = migration.Version,
                Name = migration.Name,
                AppliedAtUtc = DateTime.UtcNow
            });
        }
    });
}

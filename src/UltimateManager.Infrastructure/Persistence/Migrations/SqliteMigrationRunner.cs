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
        _migrations = migrations.OrderBy(item => item.Version).ToList();
        if (_migrations.Any(item => item.Version <= 0) ||
            _migrations.Select(item => item.Version).Distinct().Count() != _migrations.Count ||
            _migrations.Any(item => string.IsNullOrWhiteSpace(item.Name)))
        {
            throw new ArgumentException("Les migrations doivent avoir des versions positives, uniques et un nom.", nameof(migrations));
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
        var currentVersion = applied.Count == 0 ? 0 : applied.Max(item => item.Version);
        var knownVersions = _migrations.Select(item => item.Version).ToHashSet();

        if (applied.Any(item => !knownVersions.Contains(item.Version)))
        {
            throw new InvalidOperationException(
                "La base contient une version de migration inconnue de cette version de l’application.");
        }

        foreach (var migration in _migrations)
        {
            if (migration.Version <= currentVersion)
                continue;

            migration.Apply(connection);
            connection.Insert(new SqliteSchemaMigrationRow
            {
                Version = migration.Version,
                Name = migration.Name,
                AppliedAtUtc = DateTime.UtcNow
            });
        }
    });
}

using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// A single, ordered SQLite schema/data migration.
/// Implementations must be synchronous and must use only the supplied transaction connection.
/// </summary>
public interface ISqliteMigration
{
    /// <summary>A positive, monotonically increasing schema version.</summary>
    int Version { get; }

    /// <summary>Applies this migration inside the runner-owned transaction.</summary>
    void Up(SQLiteConnection connection);
}

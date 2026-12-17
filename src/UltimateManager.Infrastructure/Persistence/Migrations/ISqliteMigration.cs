using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

/// <summary>
/// A single ordered, transactional schema change.
/// Implementations must be deterministic and safe to execute once.
/// </summary>
public interface ISqliteMigration
{
    int Version { get; }
    string Name { get; }
    void Apply(SQLiteConnection connection);
}

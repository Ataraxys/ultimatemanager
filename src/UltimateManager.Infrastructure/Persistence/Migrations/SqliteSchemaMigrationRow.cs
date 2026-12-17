using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Migrations;

[Table("SchemaMigrations")]
internal sealed class SqliteSchemaMigrationRow
{
    public SqliteSchemaMigrationRow() { }
    [PrimaryKey]
    public int Version { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime AppliedAtUtc { get; set; }
}

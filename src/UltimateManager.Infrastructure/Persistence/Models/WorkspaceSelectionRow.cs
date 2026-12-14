using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Models;

/// <summary>
/// Minimal legacy-compatible view used to select a workspace before schema migrations run.
/// It intentionally excludes columns introduced by later migrations.
/// </summary>
[Table("Workspaces")]
internal sealed class WorkspaceSelectionRow
{
    public WorkspaceSelectionRow() { }
    [PrimaryKey] public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

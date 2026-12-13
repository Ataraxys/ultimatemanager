using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Models;

/// <summary>
/// SQLite representation of the existing Workspaces table.
/// Kept separate from MAUI presentation models to preserve the persisted schema.
/// </summary>
[Table("Workspaces")]
public sealed class WorkspaceRow
{
    [PrimaryKey]
    public Guid Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public Guid DefaultTemplateId { get; set; }

    public DateTime CreatedAt { get; set; }
}

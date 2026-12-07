using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Entities;

/// <summary>
/// SQLite persistence row for the active workspace. It is not a domain entity.
/// </summary>
[Table("Workspaces")]
public sealed class Workspace
{
    [PrimaryKey]
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid DefaultTemplateId { get; set; }
    public DateTime CreatedAt { get; set; }
}

using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

[Table("WorkspaceTags")]
internal sealed class WorkspaceTagRow
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NormalizedName { get; set; } = string.Empty;
    public int ColorIndex { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("ClientTags")]
internal sealed class ClientTagRow
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid WorkspaceId { get; set; }
    [Indexed]
    public Guid ClientId { get; set; }
    [Indexed]
    public Guid TagId { get; set; }
    public int DisplayOrder { get; set; }
}

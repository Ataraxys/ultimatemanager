using SQLite;

namespace UltimateManager.Infrastructure.Persistence.WhatsApp;

[Table("WhatsAppGroups")]
internal sealed class WhatsAppGroupRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InviteUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("ContactWhatsAppGroups")]
internal sealed class ContactWhatsAppGroupRow
{
    [PrimaryKey] public Guid Id { get; set; }
    [Indexed] public Guid WorkspaceId { get; set; }
    [Indexed] public Guid GroupId { get; set; }
    [Indexed] public Guid ContactId { get; set; }
    public DateTime CreatedAt { get; set; }
}
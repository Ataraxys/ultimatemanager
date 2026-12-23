namespace UltimateManager.Domain.Entities;

/// <summary>A manually managed WhatsApp group link owned by one workspace.</summary>
public sealed class WhatsAppGroup
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string InviteUrl { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
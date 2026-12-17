using SQLite;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// SQLite representation of the legacy Clients table.
/// Column names and storage types intentionally match the existing database schema.
/// </summary>
[Table("Clients")]
internal sealed class ContactRow
{
    public ContactRow() { }

    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid WorkspaceId { get; set; }
    public string Identity { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string TagsJson { get; set; } = "[]";
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string Address { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

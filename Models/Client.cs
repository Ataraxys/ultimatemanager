using System.Text.Json;
using SQLite;

namespace UltimateManager.Models;

[Table("Clients")]
public sealed class Client
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed]
    public Guid WorkspaceId { get; set; }

    // Identity is the user-facing name. Legacy name fields remain for old backups/imports.
    public string Identity { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string TagsJson { get; set; } = "[]";

    [Ignore]
    public string FullName => !string.IsNullOrWhiteSpace(Identity)
        ? Identity.Trim()
        : $"{FirstName} {LastName}".Trim();

    [Ignore]
    public string TagsDisplay
    {
        get
        {
            try
            {
                var tags = JsonSerializer.Deserialize<List<string>>(TagsJson) ?? [];
                return string.Join(" · ", tags.Where(tag => !string.IsNullOrWhiteSpace(tag)));
            }
            catch (JsonException)
            {
                return string.Empty;
            }
        }
    }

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

using System.Text.Json;

namespace UltimateManager.Domain.Clients;

/// <summary>
/// Contact aggregate. This type contains business data only and has no
/// persistence-provider attributes or platform dependencies.
/// </summary>
public sealed class Client
{
    public Guid Id { get; set; }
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

    public string FullName => !string.IsNullOrWhiteSpace(Identity)
        ? Identity.Trim()
        : $"{FirstName} {LastName}".Trim();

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
}

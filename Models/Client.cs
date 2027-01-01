using System.Text.Json;
using System.Text.Json.Serialization;
using SQLite;
using UltimateManager.Domain.Entities;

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

    private string _tagsJson = "[]";
    private IReadOnlyList<string>? _cachedTags;

    public string TagsJson
    {
        get => _tagsJson;
        set
        {
            if (string.Equals(_tagsJson, value, StringComparison.Ordinal))
                return;
            _tagsJson = value;
            _cachedTags = null;
        }
    }

    [Ignore]
    public string FullName => !string.IsNullOrWhiteSpace(Identity)
        ? Identity.Trim()
        : $"{FirstName} {LastName}".Trim();

    [Ignore]
    public IReadOnlyList<string> Tags
    {
        get
        {
            if (_cachedTags is not null)
                return _cachedTags;

            try
            {
                _cachedTags = (JsonSerializer.Deserialize<List<string>>(TagsJson) ?? [])
                    .Select(tag => tag?.Trim() ?? string.Empty)
                    .Where(tag => !string.IsNullOrWhiteSpace(tag))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
            catch (JsonException)
            {
                _cachedTags = [];
            }

            return _cachedTags;
        }
    }

    [Ignore]
    public string TagsDisplay => string.Join(" · ", Tags);

    [Ignore]
    [JsonIgnore]
    public IReadOnlyList<WorkspaceTag> TagDefinitions { get; set; } = Array.Empty<WorkspaceTag>();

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

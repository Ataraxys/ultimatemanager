namespace UltimateManager.Domain.Entities;

/// <summary>
/// A person or organization managed as a contact in a workspace.
/// This model contains business data only; persistence and presentation concerns stay outside Domain.
/// </summary>
public sealed class Contact
{
    public Guid Id { get; init; }
    public Guid WorkspaceId { get; init; }
    public string Identity { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
    public IReadOnlyList<WorkspaceTag> TagDefinitions { get; init; } = Array.Empty<WorkspaceTag>();
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string Address { get; init; } = string.Empty;
    public string PostalCode { get; init; } = string.Empty;
    public string City { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public double? Latitude { get; init; }
    public double? Longitude { get; init; }
    public string Comment { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Lossless snapshot of the legacy contact fields required by the JSON backup format.
/// TagsJson is intentionally retained as raw JSON so backup export never normalizes legacy data.
/// </summary>
public sealed record ContactBackupSnapshot(
    Guid Id,
    Guid WorkspaceId,
    string Identity,
    string FirstName,
    string LastName,
    string TagsJson,
    string PhoneNumber,
    string? Email,
    string Address,
    string PostalCode,
    string City,
    string Country,
    double? Latitude,
    double? Longitude,
    string Comment,
    DateTime CreatedAt,
    DateTime UpdatedAt);

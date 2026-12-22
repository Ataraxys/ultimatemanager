using UltimateManager.Application.Abstractions;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Maps the lossless application backup snapshot to the legacy client model
/// consumed by the JSON backup service. Raw TagsJson is deliberately copied unchanged.
/// </summary>
internal static class ContactBackupClientMapper
{
    internal static Client Map(ContactBackupSnapshot contact)
    {
        ArgumentNullException.ThrowIfNull(contact);

        return new Client
        {
            Id = contact.Id,
            WorkspaceId = contact.WorkspaceId,
            Identity = contact.Identity,
            FirstName = contact.FirstName,
            LastName = contact.LastName,
            TagsJson = contact.TagsJson,
            PhoneNumber = contact.PhoneNumber,
            Email = contact.Email,
            Address = contact.Address,
            PostalCode = contact.PostalCode,
            City = contact.City,
            Country = contact.Country,
            Latitude = contact.Latitude,
            Longitude = contact.Longitude,
            Comment = contact.Comment,
            CreatedAt = contact.CreatedAt,
            UpdatedAt = contact.UpdatedAt
        };
    }
}

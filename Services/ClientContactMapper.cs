using System.Text.Json;
using Contact = UltimateManager.Domain.Entities.Contact;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Maps the legacy MAUI Client presentation model to and from the Domain Contact entity.
/// Persistence is owned by Application use cases and Infrastructure repositories.
/// </summary>
internal static class ClientContactMapper
{
    internal static Contact Map(Client client)
    {
        IReadOnlyList<string> tags;
        try { tags = JsonSerializer.Deserialize<List<string>>(client.TagsJson) ?? []; }
        catch (JsonException) { tags = []; }

        return new Contact
        {
            Id = client.Id,
            WorkspaceId = client.WorkspaceId,
            Identity = client.Identity,
            FirstName = client.FirstName,
            LastName = client.LastName,
            Tags = tags,
            PhoneNumber = client.PhoneNumber,
            Email = client.Email,
            Address = client.Address,
            PostalCode = client.PostalCode,
            City = client.City,
            Country = client.Country,
            Latitude = client.Latitude,
            Longitude = client.Longitude,
            Comment = client.Comment,
            CreatedAt = client.CreatedAt,
            UpdatedAt = client.UpdatedAt
        };
    }

    internal static Client Map(Contact contact) => new()
    {
        Id = contact.Id,
        WorkspaceId = contact.WorkspaceId,
        Identity = contact.Identity,
        FirstName = contact.FirstName,
        LastName = contact.LastName,
        TagsJson = JsonSerializer.Serialize(contact.Tags),
        TagDefinitions = contact.TagDefinitions,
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

using UltimateManager.Domain.Clients;
using UltimateManager.Infrastructure.Persistence.Entities;

namespace UltimateManager.Infrastructure.Persistence.Mappers;

/// <summary>Maps persisted contact rows to and from the domain aggregate.</summary>
public static class ClientMapper
{
    public static Client ToDomain(ClientRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        Identity = row.Identity,
        FirstName = row.FirstName,
        LastName = row.LastName,
        TagsJson = row.TagsJson,
        PhoneNumber = row.PhoneNumber,
        Email = row.Email,
        Address = row.Address,
        PostalCode = row.PostalCode,
        City = row.City,
        Country = row.Country,
        Latitude = row.Latitude,
        Longitude = row.Longitude,
        Comment = row.Comment,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    public static ClientRow ToRow(Client client) => new()
    {
        Id = client.Id,
        WorkspaceId = client.WorkspaceId,
        Identity = client.Identity,
        FirstName = client.FirstName,
        LastName = client.LastName,
        TagsJson = client.TagsJson,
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

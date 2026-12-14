using System.Text.Json;
using UltimateManager.Application.Abstractions;
using Contact = UltimateManager.Domain.Entities.Contact;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Models;

namespace UltimateManager.Services;

/// <summary>
/// Compatibility adapter for the existing MAUI Client model.
/// All SQLite access is delegated to the Infrastructure contact repository.
/// </summary>
internal sealed class SqliteClientRepository
{
    private readonly IContactRepository _repository;

    public SqliteClientRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _repository = new SqliteContactRepository(database, workspaceContext);
    }

    public async Task<IReadOnlyList<Client>> GetAllAsync(CancellationToken cancellationToken = default) =>
        (await _repository.GetAllAsync(cancellationToken)).Select(Map).ToList();

    public async Task<Client?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var contact = await _repository.GetByIdAsync(id, cancellationToken);
        return contact is null ? null : Map(contact);
    }

    public async Task<Client> CreateAsync(Client client, CancellationToken cancellationToken = default)
    {
        var created = await _repository.CreateAsync(Map(client), cancellationToken);
        return Map(created);
    }

    public async Task<Client> UpdateAsync(Client client, CancellationToken cancellationToken = default)
    {
        var updated = await _repository.UpdateAsync(Map(client), cancellationToken);
        return Map(updated);
    }

    public async Task<IReadOnlyList<Client>> SearchAsync(string searchText, CancellationToken cancellationToken = default) =>
        (await _repository.SearchAsync(searchText, cancellationToken)).Select(Map).ToList();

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

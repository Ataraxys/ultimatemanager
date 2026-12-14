using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Atomically updates a Contact and its dynamic form values using infrastructure row models.
/// No MAUI models or presentation services cross this boundary.
/// </summary>
public sealed class SqliteContactDetailsRepository : IContactDetailsRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDetailsRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<Contact> SaveAsync(
        Contact contact,
        Guid recordId,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(fieldValues);
        if (contact.Id == Guid.Empty || recordId == Guid.Empty)
            throw new ArgumentException("L’identifiant du contact et de sa fiche sont requis.");

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.InitializeAsync(cancellationToken);

        ContactRow? savedContact = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existingContact = connection.Find<ContactRow>(contact.Id);
            if (existingContact is null || existingContact.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le contact n’existe pas dans l’espace de travail actif.");

            var record = connection.Find<EntityRecordRow>(recordId);
            if (record is null ||
                record.WorkspaceId != _workspaceContext.WorkspaceId ||
                record.ExternalEntityId != contact.Id ||
                !string.Equals(record.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La fiche dynamique n’appartient pas au contact et à l’espace actifs.");

            var now = DateTime.UtcNow;
            var candidate = Map(contact, existingContact.WorkspaceId);
            candidate.CreatedAt = existingContact.CreatedAt;
            candidate.UpdatedAt = now;
            if (connection.Update(candidate) != 1)
                throw new InvalidOperationException("La mise à jour du contact n’a modifié aucune ligne SQLite.");
            savedContact = candidate;

            foreach (var (fieldDefinitionId, valueJson) in fieldValues)
            {
                var field = connection.Find<FieldDefinitionRow>(fieldDefinitionId);
                var block = field is null ? null : connection.Find<BlockDefinitionRow>(field.BlockDefinitionId);
                var template = block is null ? null : connection.Find<EntityTemplateRow>(block.TemplateId);
                if (template is null ||
                    template.WorkspaceId != _workspaceContext.WorkspaceId ||
                    template.Id != record.TemplateId)
                    throw new InvalidOperationException("La fiche ou l’un de ses champs n’existe pas dans l’espace actif.");

                var existingValue = connection.Table<FieldValueRow>()
                    .Where(item => item.EntityRecordId == recordId && item.FieldDefinitionId == fieldDefinitionId)
                    .FirstOrDefault();
                if (existingValue is null)
                {
                    connection.Insert(new FieldValueRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        FieldDefinitionId = fieldDefinitionId,
                        ValueJson = valueJson,
                        UpdatedAt = now
                    });
                }
                else
                {
                    existingValue.ValueJson = valueJson;
                    existingValue.UpdatedAt = now;
                    if (connection.Update(existingValue) != 1)
                        throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                }
            }

            record.UpdatedAt = now;
            connection.Update(record);
        }, cancellationToken);

        return Map(savedContact ?? throw new InvalidOperationException("La sauvegarde du contact n’a pas été effectuée."));
    }

    private static ContactRow Map(Contact contact, Guid workspaceId) => new()
    {
        Id = contact.Id,
        WorkspaceId = workspaceId,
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

    private static Contact Map(ContactRow row)
    {
        IReadOnlyList<string> tags;
        try { tags = JsonSerializer.Deserialize<List<string>>(row.TagsJson) ?? []; }
        catch (JsonException) { tags = []; }

        return new Contact
        {
            Id = row.Id,
            WorkspaceId = row.WorkspaceId,
            Identity = row.Identity,
            FirstName = row.FirstName,
            LastName = row.LastName,
            Tags = tags,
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
    }
}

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
        IReadOnlyList<WorkspaceTag> savedTagDefinitions = [];
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existingContact = connection.Find<ContactRow>(contact.Id);
            if (existingContact is null || existingContact.WorkspaceId != _workspaceContext.WorkspaceId)
                throw new InvalidOperationException("Le contact n’existe pas dans l’espace de travail actif.");

            var record = connection.Find<EntityRecordRow>(recordId);
            if (record is null ||
                record.WorkspaceId != _workspaceContext.WorkspaceId ||
                record.EntityType != "Client" ||
                record.ExternalEntityId != contact.Id)
                throw new InvalidOperationException("La fiche dynamique n’appartient pas au contact et à l’espace actifs.");

            var now = DateTime.UtcNow;
            var candidate = Map(contact, existingContact.WorkspaceId);
            candidate.CreatedAt = existingContact.CreatedAt;
            candidate.UpdatedAt = now;
            var tagDefinitions = ContactTagPersistence.ReplaceForContact(
                connection, existingContact.WorkspaceId, existingContact.Id, contact.Tags, now);
            candidate.TagsJson = JsonSerializer.Serialize(tagDefinitions.Select(tag => tag.Name));
            if (connection.Update(candidate) != 1)
                throw new InvalidOperationException("La mise à jour du contact n’a modifié aucune ligne SQLite.");
            savedContact = candidate;
            savedTagDefinitions = tagDefinitions;

            if (fieldValues.Count > 0)
            {
                // Resolve the template and its field definitions once per save instead
                // of issuing field/template/value lookups for every edited field.
                var template = connection.Find<EntityTemplateRow>(record.TemplateId);
                if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId)
                    throw new InvalidOperationException("Le modèle de la fiche n’existe pas dans l’espace actif.");

                var fieldDefinitions = connection.Table<FieldDefinitionRow>()
                    .Where(item => item.TemplateId == record.TemplateId)
                    .ToList()
                    .Where(item => fieldValues.ContainsKey(item.Id))
                    .ToDictionary(item => item.Id);
                if (fieldDefinitions.Count != fieldValues.Count)
                    throw new InvalidOperationException("La fiche ou l’un de ses champs n’existe pas dans l’espace actif.");

                var existingValues = connection.Table<FieldValueRow>()
                    .Where(item => item.EntityRecordId == recordId)
                    .ToList()
                    .Where(item => fieldValues.ContainsKey(item.FieldDefinitionId))
                    .ToDictionary(item => item.FieldDefinitionId);

                foreach (var (fieldDefinitionId, valueJson) in fieldValues)
                {
                    if (existingValues.TryGetValue(fieldDefinitionId, out var existingValue))
                    {
                        existingValue.ValueJson = valueJson;
                        existingValue.UpdatedAt = now;
                        if (connection.Update(existingValue) != 1)
                            throw new InvalidOperationException("La mise à jour de la valeur du champ n’a modifié aucune ligne SQLite.");
                    }
                    else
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
                }
            }

            record.UpdatedAt = now;
            connection.Update(record);
        }, cancellationToken);

        return Map(
            savedContact ?? throw new InvalidOperationException("La sauvegarde du contact n’a pas été effectuée."),
            savedTagDefinitions);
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

    private static Contact Map(ContactRow row, IReadOnlyList<WorkspaceTag> tagDefinitions)
    {
        return new Contact
        {
            Id = row.Id,
            WorkspaceId = row.WorkspaceId,
            Identity = row.Identity,
            FirstName = row.FirstName,
            LastName = row.LastName,
            Tags = tagDefinitions.Select(tag => tag.Name).ToArray(),
            TagDefinitions = tagDefinitions,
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

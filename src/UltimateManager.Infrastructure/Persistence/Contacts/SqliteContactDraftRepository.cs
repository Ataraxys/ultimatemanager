using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Atomically persists the legacy Clients row and its Contact-owned dynamic form.
/// The MAUI presentation models never cross this adapter boundary.
/// </summary>
public sealed class SqliteContactDraftRepository : IContactDraftRepository
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDraftRepository(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    private static void ValidatePageLayout(
        ContactDraftDefinition draft,
        IReadOnlyCollection<ContactDraftField> fields)
    {
        if (draft.Pages is null)
            return;

        var blockIds = draft.Blocks.Select(block => block.SourceId).ToHashSet();
        var fieldIds = fields.Select(field => field.SourceId).ToHashSet();
        var pageIds = new HashSet<Guid>();
        var placedBlockIds = new HashSet<Guid>();
        var placedFieldIds = new HashSet<Guid>();

        foreach (var page in draft.Pages)
        {
            if (page is null || page.Id == Guid.Empty || !pageIds.Add(page.Id) ||
                string.IsNullOrWhiteSpace(page.Title) || page.Items is null)
                throw new InvalidOperationException("La structure des pages de la fiche est invalide.");

            foreach (var item in page.Items)
            {
                if (item is null)
                    throw new InvalidOperationException("Une page contient un élément invalide.");

                var validBlock = item.BlockId is Guid blockId && blockIds.Contains(blockId);
                var validField = item.FieldId is Guid fieldId && fieldIds.Contains(fieldId);
                var isBlockItem = string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase);
                var isFieldItem = string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase);
                var isListItem = string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase);
                var validList = item.ObjectKey is "agenda-widget" or "agenda" &&
                                item.BlockId is null && item.FieldId is null;

                if ((isBlockItem && (!validBlock || item.FieldId is not null)) ||
                    (isFieldItem && (!validField || item.BlockId is not null)) ||
                    (isListItem && !validList) ||
                    (!isBlockItem && !isFieldItem && !isListItem))
                    throw new InvalidOperationException("Une page référence un bloc, un champ ou une liste intégrée invalide.");

                if ((isBlockItem && !placedBlockIds.Add(item.BlockId!.Value)) ||
                    (isFieldItem && !placedFieldIds.Add(item.FieldId!.Value)))
                    throw new InvalidOperationException("Un bloc ou un champ ne peut apparaître qu’une seule fois dans la disposition des pages.");
            }
        }
    }

    public async Task<Guid> CreateAsync(
        Contact contact,
        ContactDraftDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(contact);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(fieldValues);
        if (contact.Id == Guid.Empty)
            throw new ArgumentException("L’identifiant du contact est requis.", nameof(contact));

        if (draft.Blocks is null || draft.Blocks.Any(block => block is null || block.Name is null || block.Fields is null))
            throw new InvalidOperationException("La structure de la fiche contient un bloc invalide.");

        var standaloneFields = draft.StandaloneFields ?? [];
        var fields = draft.Blocks.SelectMany(block => block.Fields).Concat(standaloneFields).ToList();
        if (fields.Any(field => field is null || field.SourceId == Guid.Empty || field.Label is null || field.SourceIdentityId == Guid.Empty) ||
            fields.Select(field => field.SourceId).Distinct().Count() != fields.Count ||
            fieldValues.Keys.Any(id => fields.All(field => field.SourceId != id)))
            throw new InvalidOperationException("La structure de la fiche contient des champs invalides ou dupliqués.");

        var sourceIdentityIds = fields.Select(field => field.SourceIdentityId ?? field.SourceId).ToList();
        if (sourceIdentityIds.Distinct().Count() != sourceIdentityIds.Count)
            throw new InvalidOperationException("La structure de la fiche contient plusieurs champs partageant la même identité source.");

        ValidatePageLayout(draft, fields);

        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var workspaceId = _workspaceContext.WorkspaceId;
        var templateId = Guid.NewGuid();
        var recordId = Guid.NewGuid();
        var clonedFieldIds = new Dictionary<Guid, Guid>();
        var clonedBlockIds = new Dictionary<Guid, Guid>();

        await _database.ExecuteTransactionAsync(connection =>
        {
            if (connection.Find<ContactRow>(contact.Id) is not null)
                throw new InvalidOperationException("Un contact portant cet identifiant existe déjà.");

            var contactRow = new ContactRow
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
                CreatedAt = contact.CreatedAt == default ? now : contact.CreatedAt,
                UpdatedAt = now
            };
            connection.Insert(contactRow);
            var tagDefinitions = ContactTagPersistence.ReplaceForContact(
                connection, workspaceId, contact.Id, contact.Tags, now);
            contactRow.TagsJson = JsonSerializer.Serialize(tagDefinitions.Select(tag => tag.Name));
            connection.Update(contactRow);

            var entityType = string.IsNullOrWhiteSpace(draft.EntityType) ? "Client" : draft.EntityType.Trim();
            if (!string.Equals(entityType, "Client", StringComparison.Ordinal))
                throw new InvalidOperationException("Un brouillon de contact doit utiliser une structure de type Client.");
            var templateRow = new EntityTemplateRow
            {
                Id = templateId,
                WorkspaceId = workspaceId,
                OwnerEntityId = contact.Id,
                OwnerEntityType = "Client",
                IsReusable = false,
                Name = $"Fiche de {contact.Id:N}",
                EntityType = entityType,
                CreatedAt = now,
                UpdatedAt = now
            };
            connection.Insert(templateRow);
            connection.Insert(new EntityRecordRow
            {
                Id = recordId,
                WorkspaceId = workspaceId,
                TemplateId = templateId,
                ExternalEntityId = contact.Id,
                EntityType = entityType,
                CreatedAt = now,
                UpdatedAt = now
            });

            foreach (var draftBlock in draft.Blocks.OrderBy(item => item.DisplayOrder))
            {
                var blockId = Guid.NewGuid();
                var blockName = (draftBlock.Name ?? string.Empty).Trim();
                clonedBlockIds.Add(draftBlock.SourceId, blockId);
                connection.Insert(new BlockDefinitionRow
                {
                    Id = blockId,
                    TemplateId = templateId,
                    Name = blockName,
                    DisplayOrder = draftBlock.DisplayOrder
                });
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    BlockDefinitionId = blockId,
                    Name = blockName,
                    DisplayOrder = draftBlock.DisplayOrder
                });

                foreach (var sourceField in draftBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    var fieldId = Guid.NewGuid();
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = fieldId,
                        BlockDefinitionId = blockId,
                        TemplateId = templateId,
                        SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                        Label = (sourceField.Label ?? string.Empty).Trim(),
                        FieldType = (int)sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson ?? "[]"
                    });
                    clonedFieldIds.Add(sourceField.SourceId, fieldId);
                }
            }

            foreach (var sourceField in standaloneFields.OrderBy(item => item.DisplayOrder))
            {
                var fieldId = Guid.NewGuid();
                connection.Insert(new FieldDefinitionRow
                {
                    Id = fieldId,
                    BlockDefinitionId = null,
                    TemplateId = templateId,
                    SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                    Label = (sourceField.Label ?? string.Empty).Trim(),
                    FieldType = (int)sourceField.FieldType,
                    DisplayOrder = sourceField.DisplayOrder,
                    OptionsJson = sourceField.OptionsJson ?? "[]"
                });
                clonedFieldIds.Add(sourceField.SourceId, fieldId);
            }

            IReadOnlyList<DynamicFormTemplatePage> sourcePages = draft.Pages is { Count: > 0 }
                ? draft.Pages
                : [new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0,
                    clonedBlockIds.Keys.Select((id, index) => new DynamicFormTemplatePageItem("Block", id, null, index))
                        .Concat(standaloneFields.Select((field, index) =>
                            new DynamicFormTemplatePageItem("Field", null, field.SourceId, clonedBlockIds.Count + index)))
                        .ToArray())];
            var clonedPages = sourcePages.OrderBy(page => page.DisplayOrder).Select((page, pageOrder) =>
                new DynamicFormTemplatePage(
                    Guid.NewGuid(),
                    page.Title,
                    pageOrder,
                    page.Items.Select(item =>
                    {
                        var blockId = item.BlockId is Guid sourceBlockId && clonedBlockIds.TryGetValue(sourceBlockId, out var mappedBlockId)
                            ? mappedBlockId : (Guid?)null;
                        var fieldId = item.FieldId is Guid sourceFieldId && clonedFieldIds.TryGetValue(sourceFieldId, out var mappedFieldId)
                            ? mappedFieldId : (Guid?)null;
                        return item with { BlockId = blockId, FieldId = fieldId };
                    })
                    .Where(item => item.BlockId is not null || item.FieldId is not null ||
                        string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase))
                    .ToArray())).ToArray();
            templateRow.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(clonedPages));
            connection.Update(templateRow);

            foreach (var (sourceFieldId, valueJson) in fieldValues)
            {
                connection.Insert(new FieldValueRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    FieldDefinitionId = clonedFieldIds[sourceFieldId],
                    ValueJson = valueJson ?? string.Empty,
                    UpdatedAt = now
                });
            }
        }, cancellationToken);

        return recordId;
    }
}

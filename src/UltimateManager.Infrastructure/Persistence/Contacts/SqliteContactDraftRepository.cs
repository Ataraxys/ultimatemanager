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

        if (draft.Blocks is null || draft.Blocks.Any(block => block is null || string.IsNullOrWhiteSpace(block.Name) || block.Fields is null))
            throw new InvalidOperationException("La structure de la fiche contient un bloc invalide.");

        var standaloneFields = draft.StandaloneFields ?? [];
        var fields = draft.Blocks.SelectMany(block => block.Fields).Concat(standaloneFields).ToList();
        if (fields.Any(field => field.SourceId == Guid.Empty) ||
            fields.Select(field => field.SourceId).Distinct().Count() != fields.Count ||
            fieldValues.Keys.Any(id => fields.All(field => field.SourceId != id)))
            throw new InvalidOperationException("La structure de la fiche contient des champs invalides ou dupliqués.");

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

            connection.Insert(new ContactRow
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
            });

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
                    .Where(item => item.BlockId is not null || item.FieldId is not null)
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

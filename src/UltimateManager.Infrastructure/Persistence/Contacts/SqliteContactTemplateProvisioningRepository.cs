using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>Creates a private Contact template and its first record atomically.</summary>
public sealed class SqliteContactTemplateProvisioningRepository : IContactTemplateProvisioningRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateProvisioningRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<ContactTemplateProvisioningResult> EnsurePrivateAsync(
        Guid workspaceId,
        Guid contactId,
        Guid sourceTemplateId,
        ReusableContactTemplateDefinition? source,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (contactId == Guid.Empty)
            throw new ArgumentException("Le contact est requis.", nameof(contactId));
        if (source is not null && !string.Equals(source.EntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Seuls les modèles de contact peuvent être provisionnés.");
        if (sourceTemplateId == Guid.Empty && source is not null)
            throw new InvalidOperationException("Une définition source doit être associée à un identifiant de modèle existant.");

        ContactTemplateProvisioningResult? result = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Table<EntityRecordRow>()
                .Where(record => record.WorkspaceId == workspaceId &&
                                record.EntityType == "Client" &&
                                record.ExternalEntityId == contactId)
                .OrderByDescending(record => record.UpdatedAt)
                .FirstOrDefault();
            if (existing is not null)
            {
                result = new ContactTemplateProvisioningResult(existing.Id, existing.TemplateId, false);
                return;
            }

            EntityTemplateRow? sourceTemplate = null;
            if (sourceTemplateId != Guid.Empty)
            {
                sourceTemplate = connection.Find<EntityTemplateRow>(sourceTemplateId);
                if (sourceTemplate is null || sourceTemplate.WorkspaceId != workspaceId ||
                    !sourceTemplate.IsReusable || sourceTemplate.OwnerEntityId is not null ||
                    !string.Equals(sourceTemplate.EntityType, "Client", StringComparison.Ordinal))
                    throw new InvalidOperationException(
                        "Le template source doit être un modèle réutilisable de contact appartenant à cet espace de travail.");

                var sourceBlockIds = connection.Table<BlockDefinitionRow>()
                    .Where(block => block.TemplateId == sourceTemplateId)
                    .Select(block => block.Id)
                    .ToHashSet();
                var sourceFields = connection.Table<FieldDefinitionRow>()
                    .Where(field => field.TemplateId == sourceTemplateId)
                    .ToDictionary(field => field.Id);
                var standaloneFields = source?.StandaloneFields ?? [];
                if (source is null ||
                    source.Blocks is null ||
                    source.Blocks.Any(block => block is null || block.SourceId == Guid.Empty ||
                        !sourceBlockIds.Contains(block.SourceId) || block.Name is null ||
                        block.Fields is null) ||
                    source.Blocks.Select(block => block.SourceId).Distinct().Count() != source.Blocks.Count ||
                    standaloneFields.Any(field => field is null || field.SourceId == Guid.Empty || field.Label is null || field.SourceIdentityId == Guid.Empty ||
                        !Enum.IsDefined(typeof(FieldType), field.FieldType) ||
                        !sourceFields.ContainsKey(field.SourceId) ||
                        sourceFields[field.SourceId].BlockDefinitionId is not null) ||
                    source.Blocks.SelectMany(block => block.Fields).Any(field =>
                        field is null || field.SourceId == Guid.Empty || field.Label is null || field.SourceIdentityId == Guid.Empty ||
                        !Enum.IsDefined(typeof(FieldType), field.FieldType) ||
                        !sourceFields.ContainsKey(field.SourceId) ||
                        sourceFields[field.SourceId].BlockDefinitionId != blockIdForField(source.Blocks, field.SourceId)) ||
                    source.Blocks.SelectMany(block => block.Fields).Select(field => field.SourceId)
                        .Concat(standaloneFields.Select(field => field.SourceId)).Distinct().Count() !=
                        source.Blocks.Sum(block => block.Fields.Count) + standaloneFields.Count)
                    throw new InvalidOperationException("La définition du template source est invalide.");

                var sourceIdentityIds = source.Blocks.SelectMany(block => block.Fields)
                    .Concat(standaloneFields)
                    .Select(field => field.SourceIdentityId ?? field.SourceId).ToList();
                if (sourceIdentityIds.Distinct().Count() != sourceIdentityIds.Count)
                    throw new InvalidOperationException("La définition du template source contient plusieurs champs partageant la même identité source.");

                var sourceBlockIdsInPages = source.Blocks.Select(block => block.SourceId).ToHashSet();
                var sourceFieldIdsInPages = source.Blocks.SelectMany(block => block.Fields)
                    .Select(field => field.SourceId).Concat(standaloneFields.Select(field => field.SourceId)).ToHashSet();
                if (source.Pages is not null)
                {
                    var pageIds = new HashSet<Guid>();
                    var placedBlockIds = new HashSet<Guid>();
                    var placedFieldIds = new HashSet<Guid>();
                    foreach (var page in source.Pages)
                    {
                        if (page is null || page.Id == Guid.Empty || !pageIds.Add(page.Id) ||
                            string.IsNullOrWhiteSpace(page.Title) || page.Items is null)
                            throw new InvalidOperationException("La disposition des pages du template source est invalide.");

                        foreach (var item in page.Items)
                        {
                            if (item is null)
                                throw new InvalidOperationException("La disposition des pages du template source est invalide.");
                            var isBlock = string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase);
                            var isField = string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase);
                            var isList = string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase);
                            var validBlock = item.BlockId is Guid blockId && sourceBlockIdsInPages.Contains(blockId);
                            var validField = item.FieldId is Guid fieldId && sourceFieldIdsInPages.Contains(fieldId);
                            var validList = item.ObjectKey is "agenda-widget" or "agenda" &&
                                            item.BlockId is null && item.FieldId is null;
                            if ((isBlock && (!validBlock || item.FieldId is not null)) ||
                                (isField && (!validField || item.BlockId is not null)) ||
                                (isList && !validList) ||
                                (!isBlock && !isField && !isList) ||
                                (isBlock && !placedBlockIds.Add(item.BlockId!.Value)) ||
                                (isField && !placedFieldIds.Add(item.FieldId!.Value)))
                                throw new InvalidOperationException("La disposition des pages du template source est invalide : référence absente ou dupliquée.");
                        }
                    }
                }

                static Guid? blockIdForField(
                    IReadOnlyList<ReusableContactTemplateBlock> blocks, Guid fieldId) =>
                    blocks.Where(block => block.Fields.Any(field => field.SourceId == fieldId))
                        .Select(block => (Guid?)block.SourceId).SingleOrDefault();
            }

            var now = DateTime.UtcNow;
            var templateId = Guid.NewGuid();
            var recordId = Guid.NewGuid();
            var entityType = source?.EntityType ?? sourceTemplate?.EntityType ?? "Client";
            if (!string.Equals(entityType, "Client", StringComparison.Ordinal))
                throw new InvalidOperationException("Une fiche Contact doit utiliser un template de type Client.");
            var templateRow = new EntityTemplateRow
            {
                Id = templateId,
                WorkspaceId = workspaceId,
                OwnerEntityId = contactId,
                OwnerEntityType = "Client",
                IsReusable = false,
                IsSystem = false,
                Name = $"Fiche de {contactId:N}",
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
                ExternalEntityId = contactId,
                EntityType = entityType,
                CreatedAt = now,
                UpdatedAt = now
            });

            if (source is null)
            {
                var blockId = Guid.NewGuid();
                connection.Insert(new BlockDefinitionRow
                {
                    Id = blockId,
                    TemplateId = templateId,
                    Name = "Adresse",
                    DisplayOrder = 0
                });
                connection.Insert(new FieldDefinitionRow
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = blockId,
                    TemplateId = templateId,
                    Label = "Adresse",
                    FieldType = (int)FieldType.Address,
                    DisplayOrder = 0
                });
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    BlockDefinitionId = blockId,
                    Name = "Adresse",
                    DisplayOrder = 0
                });
            }
            else
            {
                var blockIds = new Dictionary<Guid, Guid>();
                var fieldIds = new Dictionary<Guid, Guid>();
                foreach (var sourceBlock in source.Blocks)
                {
                    var blockId = Guid.NewGuid();
                    blockIds[sourceBlock.SourceId] = blockId;
                    connection.Insert(new BlockDefinitionRow
                    {
                        Id = blockId,
                        TemplateId = templateId,
                        Name = sourceBlock.Name,
                        DisplayOrder = sourceBlock.DisplayOrder
                    });
                    connection.Insert(new BlockInstanceRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        BlockDefinitionId = blockId,
                        Name = sourceBlock.Name,
                        DisplayOrder = sourceBlock.DisplayOrder
                    });
                    foreach (var sourceField in sourceBlock.Fields)
                    {
                        var fieldId = Guid.NewGuid();
                        fieldIds[sourceField.SourceId] = fieldId;
                        connection.Insert(new FieldDefinitionRow
                        {
                            Id = fieldId,
                            BlockDefinitionId = blockId,
                            TemplateId = templateId,
                            SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                            Label = sourceField.Label,
                            FieldType = (int)sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        });
                    }
                }

                foreach (var sourceField in source.StandaloneFields ?? [])
                {
                    var fieldId = Guid.NewGuid();
                    fieldIds[sourceField.SourceId] = fieldId;
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = fieldId,
                        BlockDefinitionId = null,
                        TemplateId = templateId,
                        SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                        Label = sourceField.Label,
                        FieldType = (int)sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson
                    });
                }

                IReadOnlyList<DynamicFormTemplatePage> sourcePages = source.Pages is { Count: > 0 }
                    ? source.Pages
                    : [new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, [])];
                var pages = sourcePages.OrderBy(page => page.DisplayOrder).Select((page, index) =>
                    new DynamicFormTemplatePage(Guid.NewGuid(), page.Title, index,
                        page.Items.Select(item => item with
                        {
                            BlockId = item.BlockId is Guid sourceBlockId && blockIds.TryGetValue(sourceBlockId, out var mappedBlockId)
                                ? mappedBlockId : null,
                            FieldId = item.FieldId is Guid sourceFieldId && fieldIds.TryGetValue(sourceFieldId, out var mappedFieldId)
                                ? mappedFieldId : null
                        }).Where(item => item.BlockId is not null || item.FieldId is not null ||
                            string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase)).ToArray())).ToArray();
                templateRow.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(pages));
                connection.Update(templateRow);
            }

            result = new ContactTemplateProvisioningResult(recordId, templateId, true);
        }, cancellationToken);

        return result ?? throw new InvalidOperationException("La fiche Contact n’a pas pu être créée.");
    }
}
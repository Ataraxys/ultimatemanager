using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Transactional SQLite adapter for applying reusable Contact templates.
/// It preserves existing values through persisted stable source-field IDs and falls back
/// to legacy Clients columns only when no dynamic value exists for that source field.
/// </summary>
public sealed class SqliteContactTemplateDistributionRepository : IContactTemplateDistributionRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateDistributionRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<ContactTemplatePropagationPreview> PreviewReusableAsync(
        Guid workspaceId,
        Guid templateId,
        ReusableContactTemplateDefinition definition,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (templateId == Guid.Empty)
            throw new ArgumentException("Le modèle source est requis.", nameof(templateId));
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Blocks);
        if (!string.Equals(definition.EntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Un modèle de contact doit rester de type Client.");

        var targets = contactIds?.Where(id => id != Guid.Empty).ToHashSet();
        var targetPageCount = definition.Pages?.Count ?? 0;
        var targetBlockCount = definition.Blocks.Count;
        var targetFieldCount = definition.Blocks.Sum(block => block.Fields.Count) +
                               (definition.StandaloneFields?.Count ?? 0);
        var targetListCount = definition.Pages?.Sum(page => page.Items.Count(item =>
            string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase))) ?? 0;
        if (targets is { Count: 0 })
            return new ContactTemplatePropagationPreview(0, 0, 0,
                targetPageCount, targetBlockCount, targetFieldCount, targetListCount,
                0, 0, 0, []);

        var requestedCount = targets?.Count ?? 0;
        var targetCount = 0;
        var missingCount = 0;
        var contactsWithValues = 0;
        var valuesToPreserve = 0;
        var blockedContacts = 0;
        var blockingReasons = new HashSet<string>(StringComparer.Ordinal);

        await _database.ExecuteTransactionAsync(connection =>
        {
            var sourceTemplate = connection.Find<EntityTemplateRow>(templateId);
            if (sourceTemplate is null || sourceTemplate.WorkspaceId != workspaceId ||
                !sourceTemplate.IsReusable || sourceTemplate.OwnerEntityId is not null ||
                !string.Equals(sourceTemplate.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Le modèle réutilisable est introuvable dans cet espace de travail.");

            ValidateDefinition(connection, templateId, definition);
            var contacts = connection.Table<ContactRow>()
                .Where(contact => contact.WorkspaceId == workspaceId)
                .ToList()
                .Where(contact => targets is null || targets.Contains(contact.Id))
                .ToList();

            targetCount = contacts.Count;
            requestedCount = targets?.Count ?? targetCount;
            missingCount = Math.Max(0, requestedCount - targetCount);
            if (missingCount > 0)
                blockingReasons.Add("Un ou plusieurs contacts sélectionnés sont introuvables dans cet espace de travail.");

            var targetFieldTypes = definition.Blocks.SelectMany(block => block.Fields)
                .Concat(definition.StandaloneFields ?? [])
                .ToDictionary(field => field.SourceIdentityId ?? field.SourceId, field => field.FieldType);

            foreach (var contact in contacts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var record = connection.Table<EntityRecordRow>()
                    .FirstOrDefault(item => item.WorkspaceId == workspaceId &&
                                            item.EntityType == "Client" &&
                                            item.ExternalEntityId == contact.Id);
                if (record is null)
                    continue;

                var oldTemplate = connection.Find<EntityTemplateRow>(record.TemplateId);
                if (oldTemplate is null || oldTemplate.WorkspaceId != workspaceId)
                {
                    blockedContacts++;
                    blockingReasons.Add("Une fiche référence un modèle source absent ou appartenant à un autre espace de travail.");
                    continue;
                }

                var oldFields = connection.Table<FieldDefinitionRow>()
                    .Where(field => field.TemplateId == oldTemplate.Id)
                    .ToList()
                    .ToDictionary(field => field.Id);
                var oldValues = connection.Table<FieldValueRow>()
                    .Where(value => value.EntityRecordId == record.Id)
                    .ToList();
                if (oldValues.Count > 0)
                    contactsWithValues++;

                var contactBlocked = false;
                if (oldValues.Any(value => !oldFields.ContainsKey(value.FieldDefinitionId)))
                {
                    contactBlocked = true;
                    blockingReasons.Add("Une valeur historique référence un champ absent de son modèle source.");
                }
                if (oldValues.GroupBy(value => value.FieldDefinitionId).Any(group => group.Count() != 1))
                {
                    contactBlocked = true;
                    blockingReasons.Add("Plusieurs valeurs historiques sont associées au même champ.");
                }
                if (contactBlocked)
                {
                    blockedContacts++;
                    continue;
                }

                var seenSourceIds = new HashSet<Guid>();
                foreach (var value in oldValues)
                {
                    var oldField = oldFields[value.FieldDefinitionId];
                    if (oldTemplate.Id != templateId && oldField.SourceFieldDefinitionId is null)
                    {
                        contactBlocked = true;
                        blockingReasons.Add("Une valeur existante n’a pas de provenance source stable (fiche historique).");
                        continue;
                    }

                    var sourceFieldId = oldTemplate.Id == templateId
                        ? oldField.SourceFieldDefinitionId ?? oldField.Id
                        : oldField.SourceFieldDefinitionId!.Value;
                    if (!seenSourceIds.Add(sourceFieldId))
                    {
                        contactBlocked = true;
                        blockingReasons.Add("Plusieurs valeurs revendiquent la même identité de champ source.");
                        continue;
                    }

                    if (!targetFieldTypes.TryGetValue(sourceFieldId, out var targetType))
                    {
                        contactBlocked = true;
                        blockingReasons.Add("Un champ contenant une valeur est absent du nouveau modèle.");
                        continue;
                    }

                    if (oldField.FieldType != (int)targetType)
                    {
                        contactBlocked = true;
                        blockingReasons.Add("Le type d’un champ contenant une valeur a changé sans conversion explicite.");
                        continue;
                    }

                    valuesToPreserve++;
                }

                if (contactBlocked)
                    blockedContacts++;
            }
        }, cancellationToken);

        return new ContactTemplatePropagationPreview(
            requestedCount,
            targetCount,
            missingCount,
            targetPageCount,
            targetBlockCount,
            targetFieldCount,
            targetListCount,
            contactsWithValues,
            valuesToPreserve,
            blockedContacts,
            blockingReasons.OrderBy(reason => reason, StringComparer.Ordinal).ToArray());
    }

    public async Task<int> ApplyReusableAsync(
        Guid workspaceId,
        Guid templateId,
        ReusableContactTemplateDefinition definition,
        IReadOnlyCollection<Guid>? contactIds,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (templateId == Guid.Empty)
            throw new ArgumentException("Le modèle source est requis.", nameof(templateId));
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Blocks);
        if (!string.Equals(definition.EntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Un modèle de contact doit rester de type Client.");

        var targets = contactIds?.Where(id => id != Guid.Empty).ToHashSet();
        if (targets is { Count: 0 })
            return 0;

        var updatedCount = 0;
        var jsonOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var sourceTemplate = connection.Find<EntityTemplateRow>(templateId);
            if (sourceTemplate is null || sourceTemplate.WorkspaceId != workspaceId ||
                !sourceTemplate.IsReusable || sourceTemplate.OwnerEntityId is not null ||
                !string.Equals(sourceTemplate.EntityType, "Client", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Le modèle réutilisable est introuvable dans cet espace de travail.");

            ValidateDefinition(connection, templateId, definition);
            var standaloneSourceFields = definition.StandaloneFields ?? [];

            var contacts = connection.Table<ContactRow>()
                .Where(contact => contact.WorkspaceId == workspaceId)
                .ToList()
                .Where(contact => targets is null || targets.Contains(contact.Id))
                .ToList();
            var workspaceContactIds = contacts.Select(contact => contact.Id).ToHashSet();
            if (targets is not null && workspaceContactIds.Count != targets.Count)
                throw new InvalidOperationException(
                    "La sélection contient des contacts introuvables dans cet espace de travail. Aucune fiche n’a été modifiée.");

            foreach (var contact in contacts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var existingRecord = connection.Table<EntityRecordRow>()
                    .FirstOrDefault(record => record.WorkspaceId == workspaceId &&
                                              record.EntityType == "Client" &&
                                              record.ExternalEntityId == contact.Id);
                if (existingRecord is null)
                {
                    var recordId = Guid.NewGuid();
                    var now = DateTime.UtcNow;
                    connection.Insert(new EntityRecordRow
                    {
                        Id = recordId,
                        WorkspaceId = workspaceId,
                        TemplateId = templateId,
                        ExternalEntityId = contact.Id,
                        EntityType = "Client",
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                    foreach (var block in definition.Blocks.OrderBy(item => item.DisplayOrder))
                    {
                        connection.Insert(new BlockInstanceRow
                        {
                            Id = Guid.NewGuid(),
                            EntityRecordId = recordId,
                            BlockDefinitionId = block.SourceId,
                            Name = block.Name,
                            DisplayOrder = block.DisplayOrder
                        });
                    }
                }
            }

            // Only records whose external contact is actually owned by this Workspace may be migrated.
            // Legacy/orphan records must not resolve an external ID to another Workspace's contact.
            var records = connection.Table<EntityRecordRow>()
                .Where(record => record.WorkspaceId == workspaceId && record.EntityType == "Client")
                .ToList()
                .Where(record => workspaceContactIds.Contains(record.ExternalEntityId) &&
                                 (targets is null || targets.Contains(record.ExternalEntityId)))
                .ToList();

            foreach (var record in records)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var oldTemplate = connection.Find<EntityTemplateRow>(record.TemplateId);
                if (oldTemplate is null || oldTemplate.WorkspaceId != workspaceId)
                    throw new InvalidOperationException(
                        "La propagation est refusée : une fiche référence un modèle source absent ou hors Workspace. Aucune donnée n’a été modifiée.");

                var oldFields = connection.Table<FieldDefinitionRow>()
                    .Where(field => field.TemplateId == oldTemplate.Id)
                    .ToList();
                var oldValues = connection.Table<FieldValueRow>()
                    .Where(value => value.EntityRecordId == record.Id).ToList();

                var oldFieldsById = oldFields.ToDictionary(field => field.Id);
                var valuesByField = oldValues.GroupBy(value => value.FieldDefinitionId).ToList();
                if (oldValues.Any(value => !oldFieldsById.ContainsKey(value.FieldDefinitionId)))
                    throw new InvalidOperationException(
                        "La propagation est refusée : une valeur historique référence un champ absent. Aucune donnée n’a été modifiée.");
                if (valuesByField.Any(group => group.Count() != 1))
                    throw new InvalidOperationException(
                        "La propagation est refusée : plusieurs valeurs historiques sont associées au même FieldDefinitionId. Aucune donnée n’a été modifiée.");

                // Private field IDs differ from reusable field IDs. Resolve persisted
                // source identity only; labels, types and positions are never identity keys.
                var targetFields = definition.Blocks.SelectMany(block => block.Fields)
                    .Concat(standaloneSourceFields)
                    .ToArray();
                var targetSourceFieldIds = targetFields
                    .Select(field => field.SourceIdentityId ?? field.SourceId)
                    .ToHashSet();
                var targetFieldTypesBySourceId = targetFields.ToDictionary(
                    field => field.SourceIdentityId ?? field.SourceId,
                    field => field.FieldType);
                if (oldValues.Any(value =>
                        !oldFieldsById.TryGetValue(value.FieldDefinitionId, out var oldField) ||
                        (oldTemplate.Id != templateId && oldField.SourceFieldDefinitionId is null)))
                    throw new InvalidOperationException(
                        "La propagation est suspendue pour ce contact : une valeur historique ne possède pas de correspondance d'identité persistée. " +
                        "Les valeurs existantes sont conservées ; aucune migration par libellé n'est autorisée.");

                var oldValuesBySourceId = new Dictionary<Guid, FieldValueRow>();
                foreach (var value in oldValues)
                {
                    var oldField = oldFieldsById[value.FieldDefinitionId];
                    // A record still using the reusable source template has the source IDs
                    // directly. A private clone must carry the persisted source-field ID.
                    var sourceFieldId = oldTemplate.Id == templateId
                        ? oldField.SourceFieldDefinitionId ?? oldField.Id
                        : oldField.SourceFieldDefinitionId!.Value;
                    if (targetFieldTypesBySourceId.TryGetValue(sourceFieldId, out var targetFieldType) &&
                        oldField.FieldType != (int)targetFieldType)
                        throw new InvalidOperationException(
                            "La propagation est refusée : un champ contenant une valeur change de type. " +
                            "Une conversion explicite et vérifiée est nécessaire avant de remplacer le modèle.");
                    if (!oldValuesBySourceId.TryAdd(sourceFieldId, value))
                        throw new InvalidOperationException(
                            "La propagation est refusée : plusieurs valeurs historiques revendiquent le même FieldDefinitionId source.");
                }

                // Never discard a populated field just because the new template omits it.
                // Until an explicit archive/removal workflow exists, fail the whole transaction
                // and leave the old template and all values untouched.
                var removedPopulatedFields = oldValuesBySourceId.Keys
                    .Where(sourceFieldId => !targetSourceFieldIds.Contains(sourceFieldId))
                    .ToArray();
                if (removedPopulatedFields.Length > 0)
                    throw new InvalidOperationException(
                        $"La propagation est refusée : {removedPopulatedFields.Length} champ(s) contenant des valeurs ne figurent pas dans le nouveau modèle. " +
                        "Aucune donnée n’a été supprimée ; archivez ou migrez explicitement ces champs avant de réessayer.");

                var valuesToApply = oldValuesBySourceId;

                // Dynamic values matching stable source IDs have been copied to the replacement record.
                connection.Execute("DELETE FROM FieldValues WHERE EntityRecordId = ?", record.Id);

                var now = DateTime.UtcNow;
                var replacementId = Guid.NewGuid();
                var replacementTemplate = new EntityTemplateRow
                {
                    Id = replacementId,
                    WorkspaceId = workspaceId,
                    OwnerEntityId = record.ExternalEntityId,
                    OwnerEntityType = "Client",
                    IsReusable = false,
                    IsSystem = false,
                    Name = $"Fiche de {record.ExternalEntityId:N}",
                    EntityType = definition.EntityType,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                connection.Insert(replacementTemplate);
                var replacementBlockIds = new Dictionary<Guid, Guid>();
                var replacementFieldIds = new Dictionary<Guid, Guid>();

                foreach (var sourceBlock in definition.Blocks.OrderBy(item => item.DisplayOrder))
                {
                    var newBlockId = Guid.NewGuid();
                    replacementBlockIds[sourceBlock.SourceId] = newBlockId;
                    connection.Insert(new BlockDefinitionRow
                    {
                        Id = newBlockId,
                        TemplateId = replacementId,
                        Name = sourceBlock.Name,
                        DisplayOrder = sourceBlock.DisplayOrder
                    });

                    foreach (var sourceField in sourceBlock.Fields.OrderBy(item => item.DisplayOrder))
                    {
                        var newFieldId = Guid.NewGuid();
                        replacementFieldIds[sourceField.SourceId] = newFieldId;
                        connection.Insert(new FieldDefinitionRow
                        {
                            Id = newFieldId,
                            BlockDefinitionId = newBlockId,
                            TemplateId = replacementId,
                            SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                            Label = sourceField.Label,
                            FieldType = (int)sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        });

                        var legacyContact = connection.Find<ContactRow>(record.ExternalEntityId);
                        var valueJson = valuesToApply.TryGetValue(sourceField.SourceIdentityId ?? sourceField.SourceId, out var existingDynamicValue)
                            ? existingDynamicValue.ValueJson
                            : legacyContact?.WorkspaceId == workspaceId
                                ? LegacyValue(legacyContact, sourceField.FieldType, jsonOptions)
                                : null;

                        if (!string.IsNullOrWhiteSpace(valueJson))
                        {
                            connection.Insert(new FieldValueRow
                            {
                                Id = Guid.NewGuid(),
                                EntityRecordId = record.Id,
                                FieldDefinitionId = newFieldId,
                                ValueJson = valueJson,
                                UpdatedAt = now
                            });
                        }
                    }
                }

                foreach (var sourceField in standaloneSourceFields.OrderBy(item => item.DisplayOrder))
                {
                    var newFieldId = Guid.NewGuid();
                    replacementFieldIds[sourceField.SourceId] = newFieldId;
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = newFieldId,
                        BlockDefinitionId = null,
                        TemplateId = replacementId,
                        SourceFieldDefinitionId = sourceField.SourceIdentityId ?? sourceField.SourceId,
                        Label = sourceField.Label,
                        FieldType = (int)sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson ?? "[]"
                    });

                    var legacyContact = connection.Find<ContactRow>(record.ExternalEntityId);
                    var valueJson = valuesToApply.TryGetValue(sourceField.SourceIdentityId ?? sourceField.SourceId, out var existingDynamicValue)
                        ? existingDynamicValue.ValueJson
                        : legacyContact?.WorkspaceId == workspaceId
                            ? LegacyValue(legacyContact, sourceField.FieldType, jsonOptions)
                            : null;
                    if (!string.IsNullOrWhiteSpace(valueJson))
                    {
                        connection.Insert(new FieldValueRow
                        {
                            Id = Guid.NewGuid(),
                            EntityRecordId = record.Id,
                            FieldDefinitionId = newFieldId,
                            ValueJson = valueJson,
                            UpdatedAt = now
                        });
                    }
                }

                IReadOnlyList<DynamicFormTemplatePage> sourcePages = definition.Pages is { Count: > 0 }
                    ? definition.Pages
                    : [new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, [])];
                var replacementPages = sourcePages.OrderBy(page => page.DisplayOrder).Select((page, index) =>
                    new DynamicFormTemplatePage(Guid.NewGuid(), page.Title, index,
                        page.Items.Select(item => item with
                        {
                            BlockId = item.BlockId is Guid sourceBlockId && replacementBlockIds.TryGetValue(sourceBlockId, out var mappedBlockId)
                                ? mappedBlockId : null,
                            FieldId = item.FieldId is Guid sourceFieldId && replacementFieldIds.TryGetValue(sourceFieldId, out var mappedFieldId)
                                ? mappedFieldId : null
                        }).Where(item => item.BlockId is not null || item.FieldId is not null ||
                            string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase)).ToArray())).ToArray();
                replacementTemplate.PageLayoutJson = JsonSerializer.Serialize(new DynamicFormTemplatePageLayout(replacementPages));
                connection.Update(replacementTemplate);

                connection.Execute("DELETE FROM BlockInstances WHERE EntityRecordId = ?", record.Id);
                foreach (var block in connection.Table<BlockDefinitionRow>()
                             .Where(item => item.TemplateId == replacementId).ToList())
                {
                    connection.Insert(new BlockInstanceRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = block.Id,
                        Name = block.Name,
                        DisplayOrder = block.DisplayOrder
                    });
                }

                // Every populated source value was validated and migrated by stable identity before this point.
                // Any missing, ambiguous, removed or incompatible value aborts the transaction before replacement.

                record.TemplateId = replacementId;
                record.EntityType = definition.EntityType;
                record.UpdatedAt = now;
                connection.Update(record);

                if (oldTemplate.OwnerEntityId is not null &&
                    oldTemplate.OwnerEntityType == "Client" &&
                    !connection.Table<EntityRecordRow>().Any(item => item.TemplateId == oldTemplate.Id))
                {
                    // A malformed/legacy record may still reference one of these definitions
                    // without referencing the template itself. Never cascade-delete its values.
                    var danglingBlockReferences = connection.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM BlockInstances bi " +
                        "INNER JOIN BlockDefinitions bd ON bd.Id = bi.BlockDefinitionId " +
                        "WHERE bd.TemplateId = ?",
                        oldTemplate.Id);
                    var danglingFieldReferences = connection.ExecuteScalar<int>(
                        "SELECT COUNT(*) FROM FieldValues fv " +
                        "INNER JOIN FieldDefinitions fd ON fd.Id = fv.FieldDefinitionId " +
                        "WHERE fd.TemplateId = ?",
                        oldTemplate.Id);
                    if (danglingBlockReferences == 0 && danglingFieldReferences == 0)
                    {
                        DeleteTemplateDefinitions(connection, oldTemplate.Id);
                        connection.Delete(oldTemplate);
                    }
                }

                updatedCount++;
            }
        }, cancellationToken);

        return updatedCount;
    }

    private static void ValidateDefinition(
        SQLite.SQLiteConnection connection,
        Guid templateId,
        ReusableContactTemplateDefinition definition)
    {
        if (definition.Blocks.Any(block => block is null ||
                block.SourceId == Guid.Empty ||
                block.Name is null ||
                block.Fields is null))
            throw new InvalidOperationException("La définition contient un bloc invalide.");

        var sourceBlocks = connection.Table<BlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId)
            .ToDictionary(block => block.Id);
        var sourceFields = connection.Table<FieldDefinitionRow>()
            .Where(field => field.TemplateId == templateId)
            .ToDictionary(field => field.Id);

        var blockIds = definition.Blocks.Select(block => block.SourceId).ToHashSet();
        if (blockIds.Count != definition.Blocks.Count ||
            blockIds.Any(id => !sourceBlocks.ContainsKey(id)))
            throw new InvalidOperationException("La définition contient des blocs absents ou dupliqués.");

        var blockFields = definition.Blocks.SelectMany(block => block.Fields).ToList();
        var standaloneFields = definition.StandaloneFields ?? [];
        var allFields = blockFields.Concat(standaloneFields).ToList();
        if (allFields.Any(field => field is null || field.SourceId == Guid.Empty ||
                field.Label is null || field.SourceIdentityId == Guid.Empty ||
                !Enum.IsDefined(typeof(FieldType), field.FieldType)))
            throw new InvalidOperationException("La définition contient un champ invalide.");

        var fieldIds = allFields.Select(field => field.SourceId).ToList();
        if (fieldIds.Distinct().Count() != fieldIds.Count ||
            fieldIds.Any(id => !sourceFields.ContainsKey(id)))
            throw new InvalidOperationException("La définition contient des champs absents ou dupliqués.");

        var sourceIdentityIds = allFields.Select(field => field.SourceIdentityId ?? field.SourceId).ToList();
        if (sourceIdentityIds.Distinct().Count() != sourceIdentityIds.Count)
            throw new InvalidOperationException("La définition contient plusieurs champs partageant la même identité source.");

        foreach (var block in definition.Blocks)
        {
            foreach (var field in block.Fields)
            {
                if (sourceFields[field.SourceId].BlockDefinitionId != block.SourceId)
                    throw new InvalidOperationException("Un champ est associé à un bloc source incorrect.");
            }
        }

        foreach (var field in standaloneFields)
        {
            if (sourceFields[field.SourceId].BlockDefinitionId is not null)
                throw new InvalidOperationException("Un champ autonome référence un bloc source.");
        }

        if (definition.Pages is null)
            return;

        var pageIds = new HashSet<Guid>();
        var placedBlockIds = new HashSet<Guid>();
        var placedFieldIds = new HashSet<Guid>();
        foreach (var page in definition.Pages)
        {
            if (page is null || page.Id == Guid.Empty || !pageIds.Add(page.Id) ||
                string.IsNullOrWhiteSpace(page.Title) || page.Items is null)
                throw new InvalidOperationException("La définition contient une page invalide.");

            foreach (var item in page.Items)
            {
                if (item is null)
                    throw new InvalidOperationException("Une page contient un élément invalide.");
                var isBlock = string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase);
                var isField = string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase);
                var isList = string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase);
                var validBlock = item.BlockId is Guid blockId && blockIds.Contains(blockId);
                var validField = item.FieldId is Guid fieldId && fieldIds.Contains(fieldId);
                var validList = item.ObjectKey is "agenda-widget" or "agenda" &&
                                item.BlockId is null && item.FieldId is null;
                if ((isBlock && (!validBlock || item.FieldId is not null)) ||
                    (isField && (!validField || item.BlockId is not null)) ||
                    (isList && !validList) ||
                    (!isBlock && !isField && !isList))
                    throw new InvalidOperationException("Une page référence un bloc, un champ ou une liste intégrée invalide.");

                if ((isBlock && !placedBlockIds.Add(item.BlockId!.Value)) ||
                    (isField && !placedFieldIds.Add(item.FieldId!.Value)))
                    throw new InvalidOperationException("Un bloc ou un champ ne peut apparaître qu’une seule fois dans la disposition des pages.");
            }
        }
    }

    private static string? LegacyValue(ContactRow? contact, FieldType type, JsonSerializerOptions options)
    {
        if (contact is null) return null;
        return type switch
        {
            FieldType.Phone when !string.IsNullOrWhiteSpace(contact.PhoneNumber) =>
                JsonSerializer.Serialize(new PhoneNumberValue { Number = contact.PhoneNumber, IsPrimary = true }, options),
            FieldType.Email when !string.IsNullOrWhiteSpace(contact.Email) =>
                JsonSerializer.Serialize(new TextValue { Text = contact.Email }, options),
            FieldType.Address when !string.IsNullOrWhiteSpace(contact.Address) ||
                                   !string.IsNullOrWhiteSpace(contact.City) ||
                                   !string.IsNullOrWhiteSpace(contact.PostalCode) =>
                JsonSerializer.Serialize(new AddressValue
                {
                    Address = string.Join(", ", new[]
                    {
                        contact.Address,
                        string.Join(" ", new[] { contact.PostalCode, contact.City }
                            .Where(item => !string.IsNullOrWhiteSpace(item))),
                        contact.Country
                    }.Where(item => !string.IsNullOrWhiteSpace(item)))
                }, options),
            _ => null
        };
    }

    private static void DeleteTemplateDefinitions(SQLite.SQLiteConnection connection, Guid templateId)
    {
        var blocks = connection.Table<BlockDefinitionRow>()
            .Where(block => block.TemplateId == templateId).ToList();
        foreach (var block in blocks)
        {
            connection.Execute(
                "DELETE FROM FieldValues WHERE EntityRecordId IN " +
                "(SELECT Id FROM EntityRecords WHERE TemplateId = ?) " +
                "AND FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE BlockDefinitionId = ?)",
                block.TemplateId, block.Id);
            connection.Execute("DELETE FROM BlockInstances WHERE BlockDefinitionId = ?", block.Id);
            connection.Execute("DELETE FROM FieldDefinitions WHERE BlockDefinitionId = ?", block.Id);
            connection.Delete(block);
        }
        connection.Execute("DELETE FROM FieldValues WHERE FieldDefinitionId IN (SELECT Id FROM FieldDefinitions WHERE TemplateId = ?)", templateId);
        connection.Execute("DELETE FROM FieldDefinitions WHERE TemplateId = ?", templateId);
    }
}
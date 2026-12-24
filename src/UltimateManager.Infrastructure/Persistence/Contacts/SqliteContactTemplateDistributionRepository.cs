using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Transactional SQLite adapter for applying reusable Contact templates.
/// It preserves existing values by matching unique (field type, normalized label) keys
/// and falls back to legacy Clients columns for contacts without matching dynamic values.
/// </summary>
public sealed class SqliteContactTemplateDistributionRepository : IContactTemplateDistributionRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateDistributionRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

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

            var sourceKeys = definition.Blocks.SelectMany(block => block.Fields)
                .Concat(standaloneSourceFields)
                .GroupBy(field => (FieldType: (int)field.FieldType, Label: Normalize(field.Label)))
                .Where(group => group.Count() == 1)
                .Select(group => group.Key)
                .ToHashSet();

            foreach (var record in records)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var oldTemplate = connection.Find<EntityTemplateRow>(record.TemplateId);
                if (oldTemplate is null || oldTemplate.WorkspaceId != workspaceId)
                    continue;

                var oldBlocks = connection.Table<BlockDefinitionRow>()
                    .Where(block => block.TemplateId == oldTemplate.Id).ToList();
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
                        "La propagation est refusée : plusieurs valeurs historiques sont associées au même champ. Aucune donnée n’a été modifiée.");

                var valuedFieldKeys = oldValues
                    .Select(value => oldFieldsById[value.FieldDefinitionId])
                    .GroupBy(field => (FieldType: field.FieldType, Label: Normalize(field.Label)))
                    .ToList();
                if (valuedFieldKeys.Any(group => group.Count() > 1))
                    throw new InvalidOperationException(
                        "La propagation est refusée : des valeurs historiques correspondent à des champs ambigus. Aucune donnée n’a été modifiée.");

                var sourceKeyCounts = definition.Blocks.SelectMany(block => block.Fields)
                    .Concat(standaloneSourceFields)
                    .GroupBy(field => (FieldType: (int)field.FieldType, Label: Normalize(field.Label)))
                    .ToDictionary(group => group.Key, group => group.Count());
                if (valuedFieldKeys.Any(group =>
                        sourceKeyCounts.TryGetValue(
                            (group.Key.FieldType, group.Key.Label), out var count) && count > 1))
                    throw new InvalidOperationException(
                        "La propagation est refusée : un champ cible est ambigu pour une valeur historique. Aucune donnée n’a été modifiée.");

                var oldValueByKey = oldValues.ToDictionary(
                    value =>
                    {
                        var field = oldFieldsById[value.FieldDefinitionId];
                        return (FieldType: field.FieldType, Label: Normalize(field.Label));
                    },
                    value => value.ValueJson);

                // Only discard values whose valid source field was deliberately removed from the
                // reusable definition. Ambiguous and orphaned values fail the transaction above.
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
                            Label = sourceField.Label,
                            FieldType = (int)sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        });

                        var key = ((int)sourceField.FieldType, Normalize(sourceField.Label));
                        string? valueJson = null;
                        if (sourceKeys.Contains(key))
                            oldValueByKey.TryGetValue(key, out valueJson);

                        if (string.IsNullOrWhiteSpace(valueJson))
                        {
                            var legacyContact = connection.Find<ContactRow>(record.ExternalEntityId);
                            if (legacyContact?.WorkspaceId == workspaceId)
                                valueJson = LegacyValue(legacyContact, sourceField.FieldType, jsonOptions);
                        }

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
                        Label = sourceField.Label,
                        FieldType = (int)sourceField.FieldType,
                        DisplayOrder = sourceField.DisplayOrder,
                        OptionsJson = sourceField.OptionsJson ?? "[]"
                    });

                    var key = ((int)sourceField.FieldType, Normalize(sourceField.Label));
                    string? valueJson = null;
                    if (sourceKeys.Contains(key))
                        oldValueByKey.TryGetValue(key, out valueJson);
                    if (string.IsNullOrWhiteSpace(valueJson))
                    {
                        var legacyContact = connection.Find<ContactRow>(record.ExternalEntityId);
                        if (legacyContact?.WorkspaceId == workspaceId)
                            valueJson = LegacyValue(legacyContact, sourceField.FieldType, jsonOptions);
                    }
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

                var sourceFields = definition.Blocks.SelectMany(block => block.Fields)
                    .Concat(standaloneSourceFields)
                    .ToArray();
                var includesAgenda = sourceFields.Any(field => field.FieldType == FieldType.Meetings);
                var includesAgendaHistory = sourceFields.Any(field => field.FieldType == FieldType.AgendaHistory);
                if (includesAgenda && !includesAgendaHistory)
                {
                    var existingBlocks = connection.Table<BlockDefinitionRow>()
                        .Where(block => block.TemplateId == replacementId)
                        .ToList();
                    var historyBlockId = Guid.NewGuid();
                    var historyBlock = new BlockDefinitionRow
                    {
                        Id = historyBlockId,
                        TemplateId = replacementId,
                        Name = "Historique agenda",
                        DisplayOrder = existingBlocks.Count == 0 ? 0 : existingBlocks.Max(block => block.DisplayOrder) + 1
                    };
                    connection.Insert(historyBlock);
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = historyBlockId,
                        TemplateId = replacementId,
                        Label = "Rendez-vous associés",
                        FieldType = (int)FieldType.AgendaHistory,
                        DisplayOrder = 0,
                        OptionsJson = "[]"
                    });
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
                        }).Where(item => item.BlockId is not null || item.FieldId is not null).ToArray())).ToArray();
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

                // Every previous value was either migrated or intentionally discarded as ambiguous/obsolete.
                // The old rows were removed before inserting the replacement values above.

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
                string.IsNullOrWhiteSpace(block.Name) ||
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
                string.IsNullOrWhiteSpace(field.Label) ||
                !Enum.IsDefined(typeof(FieldType), field.FieldType)))
            throw new InvalidOperationException("La définition contient un champ invalide.");

        var fieldIds = allFields.Select(field => field.SourceId).ToList();
        if (fieldIds.Distinct().Count() != fieldIds.Count ||
            fieldIds.Any(id => !sourceFields.ContainsKey(id)))
            throw new InvalidOperationException("La définition contient des champs absents ou dupliqués.");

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
                var validBlock = item.BlockId is Guid blockId && blockIds.Contains(blockId);
                var validField = item.FieldId is Guid fieldId && fieldIds.Contains(fieldId);
                if ((isBlock && (!validBlock || item.FieldId is not null)) ||
                    (isField && (!validField || item.BlockId is not null)) ||
                    (!isBlock && !isField))
                    throw new InvalidOperationException("Une page référence un bloc ou un champ absent de sa définition.");

                if ((isBlock && !placedBlockIds.Add(item.BlockId!.Value)) ||
                    (isField && !placedFieldIds.Add(item.FieldId!.Value)))
                    throw new InvalidOperationException("Un bloc ou un champ ne peut apparaître qu’une seule fois dans la disposition des pages.");
            }
        }
    }

    private static string Normalize(string? label) => (label ?? string.Empty).Trim().ToUpperInvariant();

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
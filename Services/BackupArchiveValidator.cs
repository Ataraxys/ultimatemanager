using System.IO.Compression;
using System.Text.Json;

namespace UltimateManager.Services;

/// <summary>
/// Validates the complete archive contract before a generated backup replaces the last known-good file.
/// This is a pre-publication integrity check, not a restore/import implementation.
/// </summary>
internal static class BackupArchiveValidator
{
    private const int LatestSupportedFormatVersion = 5;
    private const int MinimumSupportedFormatVersion = 3;
    private const int MaximumEntryCount = 20_000;
    internal const long MaximumExpandedEntryBytes = 512L * 1024 * 1024;
    internal const long MaximumExpandedArchiveBytes = 1024L * 1024 * 1024;
    private const long MaximumCompressionRatio = 1_000;
    private static readonly string[] RequiredEntries =
    [
        "manifest.json", "workspace.json", "meetings.json", "clients.json",
        "templates.json", "blocks.json", "block-templates.json",
        "block-template-fields.json", "fields.json", "records.json",
        "record-blocks.json", "values.json", "whatsapp-groups.json", "contact-whatsapp-groups.json"
    ];

    internal static void ValidateAttachmentSize(long attachmentLength, ref long cumulativeBytes)
    {
        if (attachmentLength < 0)
            throw new InvalidDataException("La taille d’une pièce jointe est invalide.");
        if (attachmentLength > MaximumExpandedEntryBytes)
            throw new InvalidDataException("Une pièce jointe dépasse la taille maximale autorisée.");

        if (cumulativeBytes < 0)
            throw new InvalidDataException("Le cumul des pièces jointes est invalide.");

        long nextTotal;
        try
        {
            nextTotal = checked(cumulativeBytes + attachmentLength);
        }
        catch (OverflowException exception)
        {
            throw new InvalidDataException("Le cumul des pièces jointes dépasse la capacité autorisée.", exception);
        }

        if (nextTotal > MaximumExpandedArchiveBytes)
            throw new InvalidDataException("Le volume des pièces jointes dépasse la taille maximale de sauvegarde.");

        cumulativeBytes = nextTotal;
    }

    public static void Validate(ZipArchive archive, Guid expectedWorkspaceId)
    {
        ArgumentNullException.ThrowIfNull(archive);
        if (expectedWorkspaceId == Guid.Empty)
            throw new ArgumentException("L’identifiant de l’espace de travail est obligatoire.", nameof(expectedWorkspaceId));

        if (archive.Entries.Count > MaximumEntryCount)
            throw new InvalidDataException("L’archive contient trop d’entrées.");

        long expandedBytes = 0;
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var entry in archive.Entries)
        {
            ValidateEntryName(entry.FullName);
            if (entry.Length > MaximumExpandedEntryBytes)
                throw new InvalidDataException($"L’entrée {entry.FullName} dépasse la taille maximale autorisée.");
            expandedBytes = checked(expandedBytes + entry.Length);
            if (expandedBytes > MaximumExpandedArchiveBytes)
                throw new InvalidDataException("La taille décompressée de l’archive dépasse la limite autorisée.");
            if (entry.Length > 1024 * 1024 && entry.CompressedLength > 0 &&
                entry.Length > (double)entry.CompressedLength * MaximumCompressionRatio)
                throw new InvalidDataException($"Le taux de compression de l’entrée {entry.FullName} est suspect.");
            if (entry.FullName is not ("manifest.json" or "workspace.json" or "meetings.json" or "clients.json" or
                "templates.json" or "blocks.json" or "block-templates.json" or "block-template-fields.json" or
                "fields.json" or "records.json" or "record-blocks.json" or "values.json" or
                "whatsapp-groups.json" or "contact-whatsapp-groups.json" or
                "list-definitions.json" or "list-templates.json" or "list-record-source-links.json" or
                "workspace-tags.json" or "client-tags.json") &&
                !entry.FullName.StartsWith("attachments/", StringComparison.Ordinal))
                throw new InvalidDataException($"L’archive contient une entrée non reconnue : {entry.FullName}.");
            if (!entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException($"L’archive contient une entrée dupliquée : {entry.FullName}.");

            // JSON sections are fully consumed by Parse below. Attachments are opaque
            // binary payloads, so explicitly drain them here as well: checking only the
            // ZIP directory metadata would allow a truncated/corrupt compressed stream
            // to be published as the latest complete backup.
            if (entry.FullName.StartsWith("attachments/", StringComparison.Ordinal))
                ValidateAttachmentPayload(entry);
        }

        foreach (var required in RequiredEntries)
        {
            if (!entries.ContainsKey(required))
                throw new InvalidDataException($"L’archive est incomplète : entrée {required} absente.");
        }

        using var manifest = Parse(entries["manifest.json"]);
        var root = manifest.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("formatVersion", out var version) ||
            !version.TryGetInt32(out var formatVersion) ||
            formatVersion < MinimumSupportedFormatVersion || formatVersion > LatestSupportedFormatVersion)
            throw new InvalidDataException("La version du format de sauvegarde est absente ou non prise en charge.");

        if (!root.TryGetProperty("workspaceId", out var workspaceIdElement) ||
            !workspaceIdElement.TryGetGuid(out var workspaceId) ||
            workspaceId != expectedWorkspaceId)
            throw new InvalidDataException("L’espace de travail du manifeste ne correspond pas à la sauvegarde capturée.");

        using var workspace = Parse(entries["workspace.json"]);
        if (workspace.RootElement.ValueKind != JsonValueKind.Object ||
            !workspace.RootElement.TryGetProperty("id", out var workspaceIdProperty) ||
            !workspaceIdProperty.TryGetGuid(out var payloadWorkspaceId) ||
            payloadWorkspaceId != expectedWorkspaceId)
            throw new InvalidDataException("La section workspace.json ne correspond pas au manifeste.");

        foreach (var name in RequiredEntries)
        {
            if (name is "manifest.json" or "workspace.json")
                continue;
            using var document = Parse(entries[name]);
        }

        if (formatVersion >= 4)
        {
            foreach (var name in new[] { "list-definitions.json", "list-templates.json", "list-record-source-links.json" })
            {
                if (!entries.TryGetValue(name, out var listEntry))
                    throw new InvalidDataException($"L’archive est incomplète : entrée {name} absente.");
                using var document = Parse(listEntry);
            }
        }

        if (formatVersion >= 5)
        {
            foreach (var name in new[] { "workspace-tags.json", "client-tags.json" })
            {
                if (!entries.TryGetValue(name, out var tagEntry))
                    throw new InvalidDataException($"L’archive est incomplète : entrée {name} absente.");
                using var document = Parse(tagEntry);
            }
        }

        ValidateDocumentAttachments(entries["fields.json"], entries["values.json"], entries);
        ValidateRelationalIntegrity(entries, expectedWorkspaceId, formatVersion);
        if (formatVersion >= 5)
            ValidateTagRelationships(entries, expectedWorkspaceId);
    }

    private static void ValidateTagRelationships(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        Guid expectedWorkspaceId)
    {
        using var clientsDocument = Parse(entries["clients.json"]);
        using var tagsDocument = Parse(entries["workspace-tags.json"]);
        using var linksDocument = Parse(entries["client-tags.json"]);
        var clientIds = ReadMap(clientsDocument.RootElement, "clients.json", item =>
        {
            var id = RequiredGuid(item, "id", "clients.json");
            var workspaceId = RequiredGuid(item, "workspaceId", "clients.json");
            if (workspaceId != expectedWorkspaceId)
                throw new InvalidDataException("Un contact appartient à un autre espace de travail.");
            return (id, true);
        }).Keys.ToHashSet();

        var tagIds = new HashSet<Guid>();
        var normalizedNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (var tag in ReadArray(tagsDocument.RootElement, "workspace-tags.json"))
        {
            var id = RequiredGuid(tag, "id", "workspace-tags.json");
            if (!tagIds.Add(id) || RequiredGuid(tag, "workspaceId", "workspace-tags.json") != expectedWorkspaceId)
                throw new InvalidDataException("Une définition de tag est dupliquée ou appartient à un autre Workspace.");
            if (!tag.TryGetProperty("name", out var nameElement) || nameElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(nameElement.GetString()))
                throw new InvalidDataException("Une définition de tag ne contient pas de nom valide.");
            if (!tag.TryGetProperty("colorIndex", out var colorElement) ||
                !colorElement.TryGetInt32(out var colorIndex) || colorIndex is < 1 or > 10)
                throw new InvalidDataException("Une définition de tag ne contient pas une couleur de palette valide.");
            var normalizedName = nameElement.GetString()!.Trim().ToUpperInvariant();
            if (!normalizedNames.Add(normalizedName))
                throw new InvalidDataException("L’archive contient deux définitions portant la même identité de tag dans un Workspace.");
        }

        var linkIds = new HashSet<Guid>();
        var pairs = new HashSet<(Guid ClientId, Guid TagId)>();
        foreach (var link in ReadArray(linksDocument.RootElement, "client-tags.json"))
        {
            var id = RequiredGuid(link, "id", "client-tags.json");
            var clientId = RequiredGuid(link, "clientId", "client-tags.json");
            var tagId = RequiredGuid(link, "tagId", "client-tags.json");
            if (!linkIds.Add(id) || RequiredGuid(link, "workspaceId", "client-tags.json") != expectedWorkspaceId ||
                !clientIds.Contains(clientId) || !tagIds.Contains(tagId) || !pairs.Add((clientId, tagId)) ||
                !link.TryGetProperty("displayOrder", out var orderElement) ||
                !orderElement.TryGetInt32(out var displayOrder) || displayOrder < 0)
                throw new InvalidDataException("Une association Client/tag est invalide, dupliquée ou inter-Workspace.");
        }
    }

    private static void ValidateRelationalIntegrity(
        IReadOnlyDictionary<string, ZipArchiveEntry> entries,
        Guid expectedWorkspaceId,
        int formatVersion)
    {
        using var workspaceDoc = Parse(entries["workspace.json"]);
        using var templatesDoc = Parse(entries["templates.json"]);
        using var clientsDoc = Parse(entries["clients.json"]);
        using var blocksDoc = Parse(entries["blocks.json"]);
        using var fieldsDoc = Parse(entries["fields.json"]);
        using var recordsDoc = Parse(entries["records.json"]);
        using var recordBlocksDoc = Parse(entries["record-blocks.json"]);
        using var valuesDoc = Parse(entries["values.json"]);
        using var meetingsDoc = Parse(entries["meetings.json"]);
        using var blockTemplatesDoc = Parse(entries["block-templates.json"]);
        using var blockTemplateFieldsDoc = Parse(entries["block-template-fields.json"]);
        using var whatsAppGroupsDoc = Parse(entries["whatsapp-groups.json"]);
        using var contactWhatsAppGroupsDoc = Parse(entries["contact-whatsapp-groups.json"]);

        var contactIds = ReadMap(clientsDoc.RootElement, "clients.json", item =>
        {
            var id = RequiredGuid(item, "id", "clients.json");
            var workspace = RequiredGuid(item, "workspaceId", "clients.json");
            if (workspace != expectedWorkspaceId) throw new InvalidDataException("Un contact appartient à un autre espace de travail.");
            return (id, true);
        });
        var groups = ReadMap(whatsAppGroupsDoc.RootElement, "whatsapp-groups.json", item =>
        {
            var id = RequiredGuid(item, "id", "whatsapp-groups.json");
            var workspace = RequiredGuid(item, "workspaceId", "whatsapp-groups.json");
            if (workspace != expectedWorkspaceId) throw new InvalidDataException("Un groupe WhatsApp appartient à un autre espace de travail.");
            if (!item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(name.GetString()))
                throw new InvalidDataException("Un groupe WhatsApp ne contient pas de nom valide.");
            if (!item.TryGetProperty("inviteUrl", out var invite) || invite.ValueKind != JsonValueKind.String ||
                !Uri.TryCreate(invite.GetString(), UriKind.Absolute, out var inviteUri) || inviteUri.Scheme != Uri.UriSchemeHttps ||
                !string.Equals(inviteUri.Host, "chat.whatsapp.com", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Un groupe WhatsApp ne contient pas de lien d’invitation valide.");
            return (id, true);
        });
        var associationIds = new HashSet<(Guid GroupId, Guid ContactId)>();
        if (contactWhatsAppGroupsDoc.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Les associations WhatsApp doivent être une liste.");
        foreach (var association in contactWhatsAppGroupsDoc.RootElement.EnumerateArray())
        {
            var groupId = RequiredGuid(association, "groupId", "contact-whatsapp-groups.json");
            var contactId = RequiredGuid(association, "contactId", "contact-whatsapp-groups.json");
            var workspaceId = RequiredGuid(association, "workspaceId", "contact-whatsapp-groups.json");
            if (workspaceId != expectedWorkspaceId || !groups.ContainsKey(groupId) || !contactIds.ContainsKey(contactId) || !associationIds.Add((groupId, contactId)))
                throw new InvalidDataException("Une association WhatsApp est invalide ou inter-espace.");
        }

        var templates = ReadMap(templatesDoc.RootElement, "templates.json", item =>
        {
            var id = RequiredGuid(item, "id", "templates.json");
            var workspace = RequiredGuid(item, "workspaceId", "templates.json");
            if (workspace != expectedWorkspaceId)
                throw new InvalidDataException("Un modèle appartient à un autre espace de travail.");
            if (!item.TryGetProperty("entityType", out var entityTypeElement) ||
                entityTypeElement.ValueKind != JsonValueKind.String ||
                string.IsNullOrWhiteSpace(entityTypeElement.GetString()))
                throw new InvalidDataException("Un modèle ne contient pas de type d’entité valide.");
            return (id, (WorkspaceId: workspace, EntityType: entityTypeElement.GetString()!));
        });
        if (!workspaceDoc.RootElement.TryGetProperty("defaultTemplateId", out var defaultTemplateElement) ||
            defaultTemplateElement.ValueKind != JsonValueKind.String ||
            !defaultTemplateElement.TryGetGuid(out var defaultTemplateId))
            throw new InvalidDataException("L’identifiant du modèle par défaut est absent ou invalide dans workspace.json.");
        if (defaultTemplateId != Guid.Empty && !templates.ContainsKey(defaultTemplateId))
            throw new InvalidDataException("Le modèle par défaut de l’espace de travail est absent de l’archive.");

        var clients = ReadMap(clientsDoc.RootElement, "clients.json", item =>
        {
            var id = RequiredGuid(item, "id", "clients.json");
            var workspace = RequiredGuid(item, "workspaceId", "clients.json");
            if (workspace != expectedWorkspaceId)
                throw new InvalidDataException("Un contact appartient à un autre espace de travail.");
            return (id, workspace);
        });
        var blocks = ReadMap(blocksDoc.RootElement, "blocks.json", item =>
        {
            var id = RequiredGuid(item, "id", "blocks.json");
            var template = RequiredGuid(item, "templateId", "blocks.json");
            if (!templates.ContainsKey(template))
                throw new InvalidDataException("Un bloc référence un modèle absent.");
            return (id, template);
        });
        var fields = ReadMap(fieldsDoc.RootElement, "fields.json", item =>
        {
            var id = RequiredGuid(item, "id", "fields.json");
            var template = RequiredGuid(item, "templateId", "fields.json");
            if (!templates.ContainsKey(template))
                throw new InvalidDataException("Un champ référence un modèle absent.");
            if (!item.TryGetProperty("fieldType", out var fieldTypeElement) ||
                !fieldTypeElement.TryGetInt32(out var fieldType) ||
                !Enum.IsDefined(typeof(UltimateManager.Domain.Enums.FieldType), fieldType))
                throw new InvalidDataException("Un type de champ est absent ou non pris en charge dans fields.json.");

            if (!item.TryGetProperty("blockDefinitionId", out var blockElement))
                throw new InvalidDataException("La propriété blockDefinitionId est absente dans fields.json.");
            if (blockElement.ValueKind == JsonValueKind.String)
            {
                if (!blockElement.TryGetGuid(out var blockId) || blockId == Guid.Empty ||
                    !blocks.TryGetValue(blockId, out var ownerTemplate) || ownerTemplate != template)
                    throw new InvalidDataException("Un champ référence un bloc absent ou d’un autre modèle.");
            }
            else if (blockElement.ValueKind != JsonValueKind.Null)
            {
                throw new InvalidDataException("La propriété blockDefinitionId est mal formée dans fields.json.");
            }
            return (id, template);
        });
        var records = ReadMap(recordsDoc.RootElement, "records.json", item =>
        {
            var id = RequiredGuid(item, "id", "records.json");
            var workspace = RequiredGuid(item, "workspaceId", "records.json");
            var template = RequiredGuid(item, "templateId", "records.json");
            if (workspace != expectedWorkspaceId ||
                !templates.TryGetValue(template, out var templateDefinition) ||
                templateDefinition.WorkspaceId != workspace)
                throw new InvalidDataException("Une fiche référence un modèle absent ou un autre espace de travail.");
            var entityType = item.TryGetProperty("entityType", out var entityTypeElement) &&
                entityTypeElement.ValueKind == JsonValueKind.String
                    ? entityTypeElement.GetString()
                    : null;
            if (string.IsNullOrWhiteSpace(entityType) ||
                !string.Equals(entityType, templateDefinition.EntityType, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Le type d’entité d’une fiche ne correspond pas au modèle associé.");
            if (string.Equals(entityType, "Client", StringComparison.OrdinalIgnoreCase) &&
                (!item.TryGetProperty("externalEntityId", out var externalEntityElement) ||
                 externalEntityElement.ValueKind != JsonValueKind.String ||
                 !externalEntityElement.TryGetGuid(out var externalEntityId) ||
                 !clients.ContainsKey(externalEntityId)))
                throw new InvalidDataException("Une fiche Client référence un contact absent ou invalide.");
            return (id, template);
        });

        _ = ReadMap(meetingsDoc.RootElement, "meetings.json", item =>
        {
            var id = RequiredGuid(item, "id", "meetings.json");
            if (RequiredGuid(item, "workspaceId", "meetings.json") != expectedWorkspaceId)
                throw new InvalidDataException("Un rendez-vous appartient à un autre espace de travail.");
            if (item.TryGetProperty("contactId", out var contact) && contact.ValueKind != JsonValueKind.Null)
            {
                if (contact.ValueKind != JsonValueKind.String || !contact.TryGetGuid(out var contactId) ||
                    !clients.ContainsKey(contactId))
                    throw new InvalidDataException("Un rendez-vous référence un contact absent ou invalide.");
            }
            return (id, true);
        });
        _ = ReadMap(recordBlocksDoc.RootElement, "record-blocks.json", item =>
        {
            var id = RequiredGuid(item, "id", "record-blocks.json");
            var recordId = RequiredGuid(item, "entityRecordId", "record-blocks.json");
            var blockId = RequiredGuid(item, "blockDefinitionId", "record-blocks.json");
            if (!records.TryGetValue(recordId, out var recordTemplate) ||
                !blocks.TryGetValue(blockId, out var blockTemplate) || recordTemplate != blockTemplate)
                throw new InvalidDataException("Une instance de bloc référence une fiche ou un bloc absent/incompatible.");
            return (id, true);
        });
        _ = ReadMap(valuesDoc.RootElement, "values.json", item =>
        {
            var id = RequiredGuid(item, "id", "values.json");
            var recordId = RequiredGuid(item, "entityRecordId", "values.json");
            var fieldId = RequiredGuid(item, "fieldDefinitionId", "values.json");
            if (!records.TryGetValue(recordId, out var recordTemplate) ||
                !fields.TryGetValue(fieldId, out var fieldTemplate) || recordTemplate != fieldTemplate)
                throw new InvalidDataException("Une valeur référence une fiche ou un champ absent/incompatible.");
            return (id, true);
        });
        if (formatVersion >= 4)
        {
            using var listDefinitionsDoc = Parse(entries["list-definitions.json"]);
            using var listTemplatesDoc = Parse(entries["list-templates.json"]);
            using var listRecordSourceLinksDoc = Parse(entries["list-record-source-links.json"]);
            var listTemplates = ReadMap(listTemplatesDoc.RootElement, "list-templates.json", item =>
            {
                var id = RequiredGuid(item, "id", "list-templates.json");
                var workspace = RequiredGuid(item, "workspaceId", "list-templates.json");
                var recordTemplateId = RequiredGuid(item, "recordTemplateId", "list-templates.json");
                if (workspace != expectedWorkspaceId || !templates.ContainsKey(recordTemplateId))
                    throw new InvalidDataException("Un modèle de liste référence un modèle de fiche absent ou un autre espace de travail.");
                if (!item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(name.GetString()))
                    throw new InvalidDataException("Un modèle de liste ne contient pas de nom valide.");
                ValidateJsonString(item, "criteriaJson", "list-templates.json");
                ValidateJsonString(item, "displayDefinitionJson", "list-templates.json");
                ValidateJsonString(item, "fieldMappingsJson", "list-templates.json");
                return (id, recordTemplateId);
            });
    
            var listDefinitions = ReadMap(listDefinitionsDoc.RootElement, "list-definitions.json", item =>
            {
                var id = RequiredGuid(item, "id", "list-definitions.json");
                var workspace = RequiredGuid(item, "workspaceId", "list-definitions.json");
                var recordTemplateId = RequiredGuid(item, "recordTemplateId", "list-definitions.json");
                if (workspace != expectedWorkspaceId || !templates.ContainsKey(recordTemplateId))
                    throw new InvalidDataException("Une liste référence un modèle de fiche absent ou un autre espace de travail.");
                if (!item.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(name.GetString()))
                    throw new InvalidDataException("Une liste ne contient pas de nom valide.");
                ValidateJsonString(item, "criteriaJson", "list-definitions.json");
                ValidateJsonString(item, "displayDefinitionJson", "list-definitions.json");
                ValidateJsonString(item, "fieldMappingsJson", "list-definitions.json");
    
                Guid? savedTemplateId = null;
                if (item.TryGetProperty("savedTemplateId", out var savedTemplate) &&
                    savedTemplate.ValueKind == JsonValueKind.String)
                {
                    if (!savedTemplate.TryGetGuid(out var parsedSavedTemplateId) ||
                        !listTemplates.ContainsKey(parsedSavedTemplateId))
                        throw new InvalidDataException("Une liste référence un modèle de liste absent.");
                    savedTemplateId = parsedSavedTemplateId;
                }
                else if (savedTemplate.ValueKind != JsonValueKind.Null)
                {
                    throw new InvalidDataException("La référence au modèle de liste est invalide.");
                }
    
                return (id, (RecordTemplateId: recordTemplateId, SavedTemplateId: savedTemplateId));
            });
    
            var sourceOccurrenceKeys = new HashSet<(Guid ListId, string SourceKey, string OccurrenceId)>();
            _ = ReadMap(listRecordSourceLinksDoc.RootElement, "list-record-source-links.json", item =>
            {
                var id = RequiredGuid(item, "id", "list-record-source-links.json");
                var workspace = RequiredGuid(item, "workspaceId", "list-record-source-links.json");
                var listId = RequiredGuid(item, "listDefinitionId", "list-record-source-links.json");
                var recordId = RequiredGuid(item, "entityRecordId", "list-record-source-links.json");
                if (workspace != expectedWorkspaceId ||
                    !listDefinitions.TryGetValue(listId, out var listDefinition) ||
                    !records.TryGetValue(recordId, out var recordTemplateId) ||
                    recordTemplateId != listDefinition.RecordTemplateId)
                    throw new InvalidDataException("Une liaison de source de liste référence une liste, une fiche ou un espace de travail incompatible.");
                if (!item.TryGetProperty("dataSourceKey", out var sourceKeyElement) ||
                    sourceKeyElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(sourceKeyElement.GetString()) ||
                    !item.TryGetProperty("sourceOccurrenceId", out var occurrenceElement) ||
                    occurrenceElement.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(occurrenceElement.GetString()))
                    throw new InvalidDataException("Une liaison de source ne contient pas de clé source ou d’identifiant d’occurrence valide.");
                if (!sourceOccurrenceKeys.Add((listId, sourceKeyElement.GetString()!, occurrenceElement.GetString()!)))
                    throw new InvalidDataException("Une occurrence source est liée plusieurs fois à la même liste.");
                return (id, true);
            });
    
    
        }

        var blockTemplates = ReadMap(blockTemplatesDoc.RootElement, "block-templates.json", item =>
        {
            var id = RequiredGuid(item, "id", "block-templates.json");
            var workspace = RequiredGuid(item, "workspaceId", "block-templates.json");
            if (workspace != expectedWorkspaceId)
                throw new InvalidDataException("Un modèle de bloc appartient à un autre espace de travail.");
            return (id, workspace);
        });
        _ = ReadMap(blockTemplateFieldsDoc.RootElement, "block-template-fields.json", item =>
        {
            var id = RequiredGuid(item, "id", "block-template-fields.json");
            var parentId = RequiredGuid(item, "blockTemplateId", "block-template-fields.json");
            if (!blockTemplates.ContainsKey(parentId))
                throw new InvalidDataException("Un champ de modèle de bloc référence un modèle absent.");
            if (!item.TryGetProperty("fieldType", out var fieldTypeElement) ||
                !fieldTypeElement.TryGetInt32(out var fieldType) ||
                !Enum.IsDefined(typeof(UltimateManager.Domain.Enums.FieldType), fieldType))
                throw new InvalidDataException("Un type de champ est absent ou non pris en charge dans block-template-fields.json.");
            return (id, parentId);
        });
    }

    private static Dictionary<Guid, TValue> ReadMap<TValue>(
        JsonElement root,
        string section,
        Func<JsonElement, (Guid Id, TValue Value)> selector)
    {
        var result = new Dictionary<Guid, TValue>();
        foreach (var item in ReadArray(root, section))
        {
            var (id, value) = selector(item);
            if (!result.TryAdd(id, value))
                throw new InvalidDataException($"La section {section} contient un identifiant dupliqué.");
        }
        return result;
    }

    private static JsonElement[] ReadArray(JsonElement root, string section)
    {
        if (root.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"La section {section} doit être un tableau.");
        return root.EnumerateArray().ToArray();
    }

    private static void ValidateJsonString(JsonElement item, string property, string section)
    {
        if (!item.TryGetProperty(property, out var jsonElement) || jsonElement.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"La propriété {property} est absente ou invalide dans {section}.");
        try
        {
            using var document = JsonDocument.Parse(jsonElement.GetString() ?? string.Empty);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"La propriété {property} contient un JSON invalide dans {section}.", exception);
        }
    }

    private static Guid RequiredGuid(JsonElement item, string property, string section)
    {
        if (item.ValueKind != JsonValueKind.Object ||
            !item.TryGetProperty(property, out var value) ||
            value.ValueKind != JsonValueKind.String ||
            !value.TryGetGuid(out var id) || id == Guid.Empty)
            throw new InvalidDataException($"Identifiant {property} absent ou invalide dans {section}.");
        return id;
    }

    private static JsonDocument Parse(ZipArchiveEntry entry)
    {
        using var stream = entry.Open();
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"La section {entry.FullName} contient un JSON invalide.", exception);
        }
    }

    private static void ValidateDocumentAttachments(
        ZipArchiveEntry fieldsEntry,
        ZipArchiveEntry valuesEntry,
        IReadOnlyDictionary<string, ZipArchiveEntry> entries)
    {
        using var fields = Parse(fieldsEntry);
        if (fields.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("La section fields.json doit être un tableau.");

        var documentFieldIds = new HashSet<Guid>();
        foreach (var field in fields.RootElement.EnumerateArray())
        {
            var id = RequiredGuid(field, "id", "fields.json");
            if (!field.TryGetProperty("fieldType", out var typeElement) ||
                !typeElement.TryGetInt32(out var fieldType))
                throw new InvalidDataException("Un type de champ est absent ou invalide dans fields.json.");
            if (fieldType == (int)UltimateManager.Domain.Enums.FieldType.Document)
                documentFieldIds.Add(id);
        }

        using var values = Parse(valuesEntry);
        if (values.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("La section values.json doit être un tableau.");

        var referencedAttachments = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values.RootElement.EnumerateArray())
        {
            var fieldId = RequiredGuid(value, "fieldDefinitionId", "values.json");
            if (!documentFieldIds.Contains(fieldId))
                continue;

            if (!value.TryGetProperty("valueJson", out var valueJson) ||
                valueJson.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Une valeur de document est mal formée.");

            var serializedValue = valueJson.GetString();
            if (string.IsNullOrWhiteSpace(serializedValue))
                continue;

            JsonDocument payloadDocument;
            try
            {
                payloadDocument = JsonDocument.Parse(serializedValue);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("Une valeur de document contient un JSON invalide.", exception);
            }

            using var payload = payloadDocument;
            if (payload.RootElement.ValueKind == JsonValueKind.Null)
                continue;
            if (payload.RootElement.ValueKind != JsonValueKind.Object ||
                !payload.RootElement.TryGetProperty("filePath", out var filePath) ||
                filePath.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Une valeur de document ne contient pas de chemin de pièce jointe valide.");

            var path = filePath.GetString();
            if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("attachments/", StringComparison.Ordinal))
                throw new InvalidDataException("Une pièce jointe référence un chemin d’archive invalide.");
            ValidateEntryName(path);
            if (!entries.ContainsKey(path))
                throw new InvalidDataException($"La pièce jointe référencée est absente de l’archive : {path}.");
            referencedAttachments.Add(path);
        }

        var orphanedAttachment = entries.Keys.FirstOrDefault(name =>
            name.StartsWith("attachments/", StringComparison.Ordinal) &&
            !referencedAttachments.Contains(name));
        if (orphanedAttachment is not null)
            throw new InvalidDataException($"L’archive contient une pièce jointe non référencée : {orphanedAttachment}.");
    }

    private static void ValidateAttachmentPayload(ZipArchiveEntry entry)
    {
        long bytesRead = 0;
        var buffer = new byte[81920];
        using var stream = entry.Open();
        while (true)
        {
            var read = stream.Read(buffer, 0, buffer.Length);
            if (read == 0)
                break;

            bytesRead = checked(bytesRead + read);
            if (bytesRead > MaximumExpandedEntryBytes)
                throw new InvalidDataException($"La pièce jointe {entry.FullName} dépasse la taille maximale autorisée.");
        }

        if (bytesRead != entry.Length)
            throw new InvalidDataException($"La pièce jointe {entry.FullName} est tronquée ou incohérente.");
    }

    private static void ValidateEntryName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.StartsWith("/", StringComparison.Ordinal) ||
            name.Contains('\\') || name.Contains(':'))
            throw new InvalidDataException($"Nom d’entrée ZIP invalide : {name}.");

        var segments = name.Split('/');
        if (segments.Any(segment => segment is "" or "." or ".."))
            throw new InvalidDataException($"Chemin d’entrée ZIP non sûr : {name}.");
    }
}

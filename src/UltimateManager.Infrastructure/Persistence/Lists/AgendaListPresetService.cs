using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Infrastructure.Persistence.Lists;

/// <summary>
/// Creates one contact-scoped appointment-history list on demand while reusing a
/// single built-in record template across contacts. It is not auto-saved as a list template.
/// </summary>
public sealed class AgendaListPresetService : IListPresetService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IListRepository _listRepository;
    private readonly IDynamicFormTemplateRepository _templateRepository;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;
    private readonly IDynamicFormStructureRepository _structureRepository;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SemaphoreSlim _creationGate = new(1, 1);

    public AgendaListPresetService(
        IListRepository listRepository,
        IDynamicFormTemplateRepository templateRepository,
        IDynamicFormTemplateCatalog templateCatalog,
        IDynamicFormStructureRepository structureRepository,
        IWorkspaceContext workspaceContext)
    {
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        _templateRepository = templateRepository ?? throw new ArgumentNullException(nameof(templateRepository));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
        _structureRepository = structureRepository ?? throw new ArgumentNullException(nameof(structureRepository));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task<ListPresetResult> GetOrCreateAgendaHistoryAsync(
        Guid contactId,
        CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty)
            throw new ArgumentException("Le contact est obligatoire.", nameof(contactId));

        await _creationGate.WaitAsync(cancellationToken);
        try
        {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        var existing = (await _listRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(list =>
            {
                if (!string.Equals(list.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase) ||
                    !string.Equals(list.Name, "Historique agenda", StringComparison.OrdinalIgnoreCase))
                    return false;
                try
                {
                    return JsonSerializer.Deserialize<AgendaListCriteria>(list.CriteriaJson, JsonOptions)?.ContactId == contactId;
                }
                catch (JsonException)
                {
                    return false;
                }
            });
        if (existing is not null)
        {
            var existingCriteria = JsonSerializer.Deserialize<AgendaListCriteria>(existing.CriteriaJson, JsonOptions)
                ?? new AgendaListCriteria(ContactId: contactId);
            var existingMappings = DeserializeFieldMappings(existing.FieldMappingsJson);
            var existingTemplateReady = await EnsureAgendaRecordTemplateStructureAsync(
                existing.RecordTemplateId, existingCriteria, existingMappings, cancellationToken);
            var requiredBlockId = ResolveConfiguredBlockId(
                existingCriteria.RequiredBlockId,
                existingTemplateReady.Blocks,
                "Informations obligatoires");
            var existingFieldDefinitions = existingTemplateReady.Blocks.SelectMany(block => block.Fields)
                .Concat(existingTemplateReady.StandaloneFields ?? [])
                .ToDictionary(field => field.Id);
            Guid? GetConfiguredIdForLegacyLabel(string label)
            {
                var sourceKey = label switch
                {
                    "Client" => "agenda.client",
                    "Date rendez-vous" => "agenda.date",
                    "Heure début" or "Heure" => "agenda.startTime",
                    "Heure fin" => "agenda.endTime",
                    "Objet" => "agenda.title",
                    "Statut" => "agenda.status",
                    "Lieu" => "agenda.location",
                    "Summary" or "Compte rendu" => "agenda.notes",
                    _ => null
                };
                if (sourceKey is not null)
                    return existingMappings.FirstOrDefault(mapping =>
                        string.Equals(mapping.SourceFieldKey, sourceKey, StringComparison.OrdinalIgnoreCase))
                        ?.FieldDefinitionId;
                return label switch
                {
                    "Commentaires" or "Commentaire" => existingCriteria.CommentsFieldId,
                    "Documents" or "Document" or "Pièces jointes" or "PJ" => existingCriteria.DocumentsFieldId,
                    "URL" => existingCriteria.UrlFieldId,
                    _ => null
                };
            }

            DynamicFormTemplateField? ResolveLegacyField(params string[] legacyLabels)
            {
                var configuredIds = legacyLabels.Select(GetConfiguredIdForLegacyLabel)
                    .Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
                if (configuredIds.Length > 1)
                    throw new InvalidOperationException(
                        $"La configuration attribue plusieurs identifiants au rôle système « {string.Join("/", legacyLabels)} ».");
                if (configuredIds.Length == 1)
                    return existingFieldDefinitions.TryGetValue(configuredIds[0], out var configuredField)
                        ? configuredField
                        : throw new InvalidOperationException(
                            $"Le rôle système « {string.Join("/", legacyLabels)} » référence un champ absent.");

                var matches = existingFieldDefinitions.Values
                    .Where(field => legacyLabels.Any(label =>
                        string.Equals(field.Label, label, StringComparison.OrdinalIgnoreCase)))
                    .ToArray();
                if (matches.Length > 1)
                    throw new InvalidOperationException(
                        $"Migration de la fiche rendez-vous impossible : plusieurs champs correspondent aux anciens libellés « {string.Join("/", legacyLabels)} ». " +
                        "Aucun champ n'a été choisi automatiquement ; les données sont conservées.");
                return matches.SingleOrDefault();
            }
            var existingFields = new Dictionary<string, DynamicFormTemplateField>(StringComparer.OrdinalIgnoreCase);
            foreach (var legacyLabel in new[]
                     {
                         "Client", "Date rendez-vous", "Heure début", "Heure fin", "Heure",
                         "Objet", "Statut", "Lieu", "Summary", "Compte rendu", "Commentaires",
                         "Commentaire", "Documents", "URL"
                     })
            {
                var match = ResolveLegacyField(legacyLabel);
                if (match is not null)
                    existingFields[legacyLabel] = match;
            }

            // Upgrade only known untouched built-in layouts. Custom user selections
            // are preserved exactly; only the defaults gain Location and Summary.
            var existingDisplay = JsonSerializer.Deserialize<ListDisplayDefinition>(
                existing.DisplayDefinitionJson, JsonOptions);
            var defaultLabels = new[]
            {
                "Client", "Date rendez-vous", "Heure début", "Objet", "Statut",
                "Lieu", "Summary", "Commentaires"
            };
            var defaultIds = defaultLabels
                .Select(label => existingFields.TryGetValue(label, out var field) ? field.Id : Guid.Empty)
                .ToHashSet();
            var requiredLabels = new[]
            {
                "Client", "Date rendez-vous", "Heure début", "Heure fin", "Objet", "Statut", "Lieu", "Summary"
            };
            var requiredIds = requiredLabels
                .Select(label => existingFields.TryGetValue(label, out var field) ? field.Id : Guid.Empty)
                .Where(id => id != Guid.Empty)
                .ToHashSet();
            var hadUnsupportedDisplayColumns = false;
            if (existingDisplay is not null)
            {
                var restrictedColumns = existingDisplay.Columns
                    .Where(column => requiredIds.Contains(column.FieldDefinitionId))
                    .OrderBy(column => column.DisplayOrder)
                    .Select((column, index) => column with { DisplayOrder = index })
                    .ToArray();
                hadUnsupportedDisplayColumns = restrictedColumns.Length != existingDisplay.Columns.Count;
                if (hadUnsupportedDisplayColumns)
                {
                    existingDisplay = new ListDisplayDefinition(
                        existingDisplay.Version,
                        restrictedColumns,
                        existingDisplay.SortFieldKey,
                        existingDisplay.SortDescending)
                    {
                        MaxVisibleOccurrences = existingDisplay.MaxVisibleOccurrences
                    };
                }
            }
            var isKnownDefaultLayout = existingDisplay is not null &&
                (existingDisplay.Columns.Count == 5 || existingDisplay.Columns.Count == 7 || existingDisplay.Columns.Count == 8) &&
                existingDisplay.Columns.All(column => defaultIds.Contains(column.FieldDefinitionId)) &&
                existingDisplay.Columns.Select(column => column.FieldDefinitionId).Distinct().Count() ==
                    existingDisplay.Columns.Count;
            if (isKnownDefaultLayout)
            {
                var columns = existingDisplay!.Columns.ToList();
                foreach (var label in defaultLabels)
                {
                    if (!existingFields.TryGetValue(label, out var field))
                        continue;
                    var index = columns.FindIndex(column => column.FieldDefinitionId == field.Id);
                    var shouldBeVisible = label is "Client" or "Date rendez-vous" or "Heure début" or
                        "Objet" or "Statut" or "Lieu" or "Summary";
                    if (index >= 0 && shouldBeVisible)
                    {
                        columns[index] = columns[index] with { Label = label };
                    }
                    else if (index < 0 && shouldBeVisible)
                    {
                        columns.Add(new ListDisplayColumn(field.Id, label, columns.Count, false));
                    }
                    else if (index >= 0 && !shouldBeVisible)
                    {
                        columns.RemoveAt(index);
                    }
                }

                var upgradedDisplay = new ListDisplayDefinition(
                    existingDisplay.Version,
                    columns.Select((column, index) => column with { DisplayOrder = index }).ToArray(),
                    existingDisplay.SortFieldKey,
                    existingDisplay.SortDescending)
                {
                    MaxVisibleOccurrences = existingDisplay.MaxVisibleOccurrences
                };
                if (!string.Equals(
                        JsonSerializer.Serialize(upgradedDisplay, JsonOptions),
                        existing.DisplayDefinitionJson,
                        StringComparison.Ordinal))
                {
                    existing = await _listRepository.SaveAsync(existing with
                    {
                        DisplayDefinitionJson = JsonSerializer.Serialize(upgradedDisplay, JsonOptions),
                        UpdatedAt = DateTime.UtcNow
                    }, cancellationToken);
                }
                existingDisplay = upgradedDisplay;
            }

            if (hadUnsupportedDisplayColumns && existingDisplay is not null)
            {
                var restrictedJson = JsonSerializer.Serialize(existingDisplay, JsonOptions);
                if (!string.Equals(restrictedJson, existing.DisplayDefinitionJson, StringComparison.Ordinal))
                {
                    existing = await _listRepository.SaveAsync(existing with
                    {
                        DisplayDefinitionJson = restrictedJson,
                        UpdatedAt = DateTime.UtcNow
                    }, cancellationToken);
                }
            }

            var mappedSummaryId = existingMappings.FirstOrDefault(mapping =>
                string.Equals(mapping.SourceFieldKey, "agenda.notes", StringComparison.OrdinalIgnoreCase))
                ?.FieldDefinitionId;
            Guid? ResolveConfiguredFieldId(Guid? configuredId, string role, params string[] legacyLabels)
            {
                if (configuredId is Guid id)
                {
                    if (!existingFieldDefinitions.ContainsKey(id))
                        throw new InvalidOperationException(
                            $"Le champ système « {role} » référence l'identifiant {id}, absent du modèle. Aucune substitution automatique n'a été effectuée.");
                    return id;
                }
                return ResolveLegacyField(legacyLabels)?.Id;
            }
            var summaryFieldId = mappedSummaryId is Guid mappedId && existingFieldDefinitions.ContainsKey(mappedId)
                ? mappedId
                : ResolveConfiguredFieldId(existingCriteria.SummaryFieldId, "Summary", "Summary", "Compte rendu");
            var commentsFieldId = ResolveConfiguredFieldId(existingCriteria.CommentsFieldId, "Commentaires", "Commentaires", "Commentaire");
            var documentsFieldId = ResolveConfiguredFieldId(existingCriteria.DocumentsFieldId, "Documents", "Documents", "Document", "Pièces jointes", "PJ");
            var urlFieldId = ResolveConfiguredFieldId(existingCriteria.UrlFieldId, "URL", "URL");
            var upgradedCriteria = existingCriteria with
            {
                RequiredBlockId = requiredBlockId,
                SummaryFieldId = summaryFieldId,
                CommentsFieldId = commentsFieldId,
                DocumentsFieldId = documentsFieldId,
                UrlFieldId = urlFieldId
            };
            var mappingsChanged = false;
            if (existingFields.TryGetValue("Heure fin", out var existingEndTimeField) &&
                !existingMappings.Any(mapping => mapping.FieldDefinitionId == existingEndTimeField.Id))
            {
                existingMappings.Add(new ListFieldSourceMapping(existingEndTimeField.Id, "agenda.endTime", true));
                mappingsChanged = true;
            }
            if (existingFields.TryGetValue("Summary", out var existingSummaryField) &&
                !existingMappings.Any(mapping => mapping.FieldDefinitionId == existingSummaryField.Id))
            {
                existingMappings.Add(new ListFieldSourceMapping(existingSummaryField.Id, "agenda.notes", false));
                mappingsChanged = true;
            }
            var criteriaChanged = existingCriteria != upgradedCriteria;
            if (mappingsChanged || criteriaChanged)
            {
                existing = await _listRepository.SaveAsync(existing with
                {
                    FieldMappingsJson = mappingsChanged
                        ? JsonSerializer.Serialize(existingMappings, JsonOptions)
                        : existing.FieldMappingsJson,
                    CriteriaJson = criteriaChanged
                        ? JsonSerializer.Serialize(upgradedCriteria, JsonOptions)
                        : existing.CriteriaJson,
                    UpdatedAt = DateTime.UtcNow
                }, cancellationToken);
            }
            return new ListPresetResult(existing, false);
        }

        var recordTemplate = (await _templateCatalog.GetAvailableAsync(cancellationToken))
            .FirstOrDefault(template =>
                string.Equals(template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase));

        if (recordTemplate is null)
            recordTemplate = await _templateRepository.CreateAsync("Fiche rendez-vous", "ListItem", cancellationToken);

        recordTemplate = await EnsureAgendaRecordTemplateStructureAsync(
            recordTemplate.Id, null, [], cancellationToken);

        var fieldsById = recordTemplate.Blocks.SelectMany(block => block.Fields)
            .Concat(recordTemplate.StandaloneFields ?? [])
            .ToDictionary(field => field.Id);
        DynamicFormTemplateField RequiredField(string label)
        {
            var matches = fieldsById.Values
                .Where(field => string.Equals(field.Label, label, StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (matches.Length != 1)
                throw new InvalidOperationException(matches.Length == 0
                    ? $"Le champ système « {label} » est absent du modèle Fiche rendez-vous."
                    : $"Le modèle Fiche rendez-vous contient plusieurs champs « {label} ». La création de la liste est arrêtée pour éviter une association arbitraire.");
            return matches[0];
        }

        var clientField = RequiredField("Client");
        var dateField = RequiredField("Date rendez-vous");
        var startTimeField = RequiredField("Heure début");
        var endTimeField = RequiredField("Heure fin");
        var subjectField = RequiredField("Objet");
        var statusField = RequiredField("Statut");
        var locationField = RequiredField("Lieu");
        var summaryField = RequiredField("Summary");

        var display = new ListDisplayDefinition(
            1,
            [
                new ListDisplayColumn(clientField.Id, "Client", 0, true),
                new ListDisplayColumn(dateField.Id, "Date", 1, true),
                new ListDisplayColumn(startTimeField.Id, "Heure", 2, true),
                new ListDisplayColumn(subjectField.Id, "Objet", 3, true),
                new ListDisplayColumn(statusField.Id, "Statut", 4, true),
                new ListDisplayColumn(locationField.Id, "Lieu", 5, false),
                new ListDisplayColumn(summaryField.Id, "Summary", 6, false)
            ],
            "agenda.startAt",
            true);

        var mappings = new List<ListFieldSourceMapping>
        {
            new(clientField.Id, "agenda.client", false),
            new(dateField.Id, "agenda.date", true),
            new(startTimeField.Id, "agenda.startTime", true),
            new(endTimeField.Id, "agenda.endTime", true),
            new(subjectField.Id, "agenda.title", true),
            new(statusField.Id, "agenda.status", true),
            new(locationField.Id, "agenda.location", false),
            new(summaryField.Id, "agenda.notes", false)
        };

        var now = DateTime.UtcNow;
        var created = await _listRepository.SaveAsync(new ListDefinition(
            Guid.NewGuid(),
            _workspaceContext.WorkspaceId,
            "Historique agenda",
            "Historique des rendez-vous liés à la fiche, avec compte rendu, commentaires, documents et URL.",
            "agenda",
            JsonSerializer.Serialize(new AgendaListCriteria(
                ContactId: contactId,
                RequiredBlockId: recordTemplate.Blocks
                    .FirstOrDefault(block => string.Equals(block.Name, "Informations obligatoires", StringComparison.OrdinalIgnoreCase))
                    ?.Id,
                SummaryFieldId: summaryField.Id,
                CommentsFieldId: FindUniqueFieldId(fieldsById.Values, "Commentaires", "Commentaire"),
                DocumentsFieldId: FindUniqueFieldId(fieldsById.Values, "Documents"),
                UrlFieldId: FindUniqueFieldId(fieldsById.Values, "URL")), JsonOptions),
            recordTemplate.Id,
            JsonSerializer.Serialize(display, JsonOptions),
            null,
            true,
            now,
            now,
            JsonSerializer.Serialize(mappings, JsonOptions)), cancellationToken);
        return new ListPresetResult(created, true);
        }
        finally
        {
            _creationGate.Release();
        }
    }

    private static Guid ResolveConfiguredBlockId(
        Guid? configuredId,
        IReadOnlyList<DynamicFormTemplateBlock> blocks,
        string legacyName)
    {
        if (configuredId is Guid id)
        {
            if (blocks.Any(block => block.Id == id))
                return id;
            throw new InvalidOperationException(
                $"La section système « {legacyName} » référence un identifiant absent du modèle. Aucune substitution automatique n'a été effectuée.");
        }

        var matches = blocks.Where(block =>
            string.Equals(block.Name, legacyName, StringComparison.OrdinalIgnoreCase)).ToArray();
        if (matches.Length != 1)
            throw new InvalidOperationException(
                $"Migration impossible : {matches.Length} sections correspondent à « {legacyName} ». " +
                "Aucune section n'a été sélectionnée automatiquement.");
        return matches[0].Id;
    }

    private static Guid? FindUniqueFieldId(IEnumerable<DynamicFormTemplateField> fields, params string[] legacyLabels)
    {
        var matches = fields.Where(field => legacyLabels.Any(label =>
            string.Equals(field.Label, label, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (matches.Length > 1)
            throw new InvalidOperationException(
                $"Migration impossible : plusieurs champs correspondent aux rôles système ({string.Join(", ", legacyLabels)}). " +
                "Aucune association automatique n'a été effectuée.");
        return matches.SingleOrDefault()?.Id;
    }

    private static List<ListFieldSourceMapping> DeserializeFieldMappings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try { return JsonSerializer.Deserialize<List<ListFieldSourceMapping>>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private async Task<DynamicFormTemplate> EnsureAgendaRecordTemplateStructureAsync(
        Guid templateId,
        AgendaListCriteria? configuredCriteria,
        IReadOnlyList<ListFieldSourceMapping> configuredMappings,
        CancellationToken cancellationToken)
    {
        var template = await _templateCatalog.GetByIdAsync(templateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche rendez-vous est introuvable.");
        var pageId = template.Pages?.OrderBy(page => page.DisplayOrder).FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("Le modèle de fiche ne contient aucune page.");

        var defaultFields = new (string Label, FieldType Type)[]
        {
            ("Client", FieldType.ShortText),
            ("Date rendez-vous", FieldType.Date),
            ("Heure début", FieldType.ShortText),
            ("Heure fin", FieldType.ShortText),
            ("Objet", FieldType.ShortText),
            ("Statut", FieldType.ShortText),
            ("Lieu", FieldType.ShortText),
            ("Summary", FieldType.LongText),
            ("Commentaires", FieldType.LongText),
            ("Documents", FieldType.Document)
        };
        var allExistingFields = template.Blocks.SelectMany(block => block.Fields)
            .Concat(template.StandaloneFields ?? [])
            .ToArray();
        var legacySystemLabels = defaultFields.Select(field => field.Label)
            .Concat(["Heure", "Compte rendu", "Commentaire", "Document", "Pièces jointes", "PJ"])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var configuredSystemFieldIds = configuredMappings.Select(mapping => mapping.FieldDefinitionId)
            .Concat(new[]
            {
                configuredCriteria?.SummaryFieldId,
                configuredCriteria?.CommentsFieldId,
                configuredCriteria?.DocumentsFieldId,
                configuredCriteria?.UrlFieldId
            }.Where(id => id.HasValue).Select(id => id!.Value))
            .ToHashSet();
        var ambiguousLegacyLabels = allExistingFields
            .Where(field => legacySystemLabels.Contains(field.Label))
            .GroupBy(field => field.Label, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1 &&
                group.Count(field => configuredSystemFieldIds.Contains(field.Id)) != 1)
            .Select(group => group.Key)
            .ToArray();
        if (ambiguousLegacyLabels.Length > 0)
            throw new InvalidOperationException(
                $"Migration de la fiche rendez-vous suspendue : les libellés historiques suivants sont dupliqués sans identifiant système permettant de les distinguer ({string.Join(", ", ambiguousLegacyLabels)}). " +
                "Aucune donnée ni structure n'a été choisie ou fusionnée automatiquement.");
        var existingLabels = allExistingFields.Select(field => field.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var defaultField in defaultFields)
        {
            var hasLegacyStartTime = string.Equals(defaultField.Label, "Heure début", StringComparison.OrdinalIgnoreCase) &&
                                     existingLabels.Contains("Heure");
            var hasLegacySummary = string.Equals(defaultField.Label, "Summary", StringComparison.OrdinalIgnoreCase) &&
                                   existingLabels.Contains("Compte rendu");
            if (existingLabels.Contains(defaultField.Label) || hasLegacyStartTime || hasLegacySummary)
                continue;
            await AddFieldAsync(template.Id, pageId, defaultField.Label, defaultField.Type, cancellationToken);
        }

        template = await _templateCatalog.GetByIdAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche rendez-vous est introuvable après initialisation.");

        var detailLabels = new HashSet<string>(
            ["Client", "Date rendez-vous", "Heure", "Heure début", "Heure fin", "Objet", "Statut", "Lieu"],
            StringComparer.OrdinalIgnoreCase);
        var summaryLabels = new HashSet<string>(["Summary", "Compte rendu"], StringComparer.OrdinalIgnoreCase);
        var commentLabels = new HashSet<string>(["Commentaires", "Commentaire"],
            StringComparer.OrdinalIgnoreCase);
        var documentLabels = new HashSet<string>(["Documents", "Document", "Pièces jointes", "PJ"],
            StringComparer.OrdinalIgnoreCase);
        var roleByFieldId = new Dictionary<Guid, string>();
        foreach (var mapping in configuredMappings)
            roleByFieldId[mapping.FieldDefinitionId] = mapping.SourceFieldKey;
        if (configuredCriteria?.SummaryFieldId is Guid summaryId) roleByFieldId[summaryId] = "agenda.notes";
        if (configuredCriteria?.CommentsFieldId is Guid commentsId) roleByFieldId[commentsId] = "system.comments";
        if (configuredCriteria?.DocumentsFieldId is Guid documentsId) roleByFieldId[documentsId] = "system.documents";
        if (configuredCriteria?.UrlFieldId is Guid urlId) roleByFieldId[urlId] = "system.url";

        // Legacy labels are consulted only once, when an old list has no persisted
        // role ID. After migration all runtime behavior is keyed by FieldDefinition.Id.
        foreach (var group in template.Blocks.SelectMany(block => block.Fields)
                     .Concat(template.StandaloneFields ?? [])
                     .Where(field => legacySystemLabels.Contains(field.Label))
                     .GroupBy(field => field.Label, StringComparer.OrdinalIgnoreCase))
        {
            var alreadyConfigured = group.Where(field => roleByFieldId.ContainsKey(field.Id)).ToArray();
            if (alreadyConfigured.Length == 1)
                continue;
            if (group.Count() != 1)
                throw new InvalidOperationException($"Le rôle système « {group.Key} » est ambigu dans l'ancien modèle.");
            var field = group.Single();
            roleByFieldId[field.Id] = detailLabels.Contains(field.Label) || summaryLabels.Contains(field.Label)
                ? "system.required"
                : commentLabels.Contains(field.Label)
                    ? "system.comments"
                    : documentLabels.Contains(field.Label)
                        ? "system.documents"
                        : "system.unknown";
        }

        DynamicFormTemplateBlock? ResolveLegacyBlock(params string[] legacyNames)
        {
            var matches = template.Blocks.Where(block => legacyNames.Any(name =>
                string.Equals(block.Name, name, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (matches.Length > 1)
                throw new InvalidOperationException(
                    $"Migration de la fiche rendez-vous suspendue : plusieurs blocs correspondent à « {string.Join("/", legacyNames)} ». " +
                    "Aucune structure n'a été fusionnée automatiquement.");
            return matches.SingleOrDefault();
        }
        DynamicFormTemplateBlock? ResolveConfiguredBlock(Guid? configuredId, string role, params string[] legacyNames)
        {
            if (configuredId is Guid id)
            {
                var configured = template.Blocks.SingleOrDefault(block => block.Id == id);
                return configured ?? throw new InvalidOperationException(
                    $"Le bloc système « {role} » référence l'identifiant {id}, absent du modèle.");
            }
            return ResolveLegacyBlock(legacyNames);
        }

        DynamicFormTemplateBlock? FindContainingBlock(Guid? fieldId, string role, params string[] legacyNames)
        {
            if (fieldId is Guid id)
            {
                var matches = template.Blocks.Where(block => block.Fields.Any(field => field.Id == id)).ToArray();
                if (matches.Length > 1)
                    throw new InvalidOperationException($"Le champ système « {role} » est associé à plusieurs blocs.");
                return matches.SingleOrDefault();
            }
            return ResolveLegacyBlock(legacyNames);
        }

        var detailBlock = ResolveConfiguredBlock(
            configuredCriteria?.RequiredBlockId, "Informations obligatoires",
            "Informations obligatoires", "Détails du rendez-vous", "Rendez-vous");
        var commentBlock = FindContainingBlock(
            configuredCriteria?.CommentsFieldId, "Commentaires", "Commentaires", "Compte rendu");
        var documentBlock = FindContainingBlock(
            configuredCriteria?.DocumentsFieldId, "Documents", "Documents / PJ", "Documents");

        var detailBlockId = detailBlock?.Id ?? Guid.NewGuid();
        var commentBlockId = commentBlock?.Id ?? Guid.NewGuid();
        var documentBlockId = documentBlock?.Id ?? Guid.NewGuid();
        var required = new List<DynamicFormTemplateField>();
        var comments = new List<DynamicFormTemplateField>();
        var documents = new List<DynamicFormTemplateField>();
        var otherBlocks = new List<DynamicFormTemplateBlock>();
        var retainedStandaloneFields = new List<DynamicFormTemplateField>();
        var movedFieldIds = new HashSet<Guid>();
        var generatedCustomBlockIds = new HashSet<Guid>();

        foreach (var block in template.Blocks.OrderBy(block => block.DisplayOrder))
        {
            var retained = new List<DynamicFormTemplateField>();
            foreach (var field in block.Fields)
            {
                if (IsKnownField(field))
                {
                    AddToTarget(field);
                    movedFieldIds.Add(field.Id);
                }
                else
                {
                    retained.Add(field);
                }
            }
            if (retained.Count > 0)
            {
                if (block.Id == detailBlockId || block.Id == commentBlockId || block.Id == documentBlockId)
                {
                    var customBlockId = Guid.NewGuid();
                    generatedCustomBlockIds.Add(customBlockId);
                    otherBlocks.Add(new DynamicFormTemplateBlock(
                        customBlockId, "Champs personnalisés", otherBlocks.Count + 3, retained));
                }
                else
                {
                    otherBlocks.Add(block with { Fields = retained });
                }
            }
        }

        foreach (var field in template.StandaloneFields ?? [])
        {
            if (IsKnownField(field))
            {
                AddToTarget(field);
                movedFieldIds.Add(field.Id);
            }
            else
            {
                retainedStandaloneFields.Add(field);
            }
        }

        void AddToTarget(DynamicFormTemplateField field)
        {
            if (!roleByFieldId.TryGetValue(field.Id, out var role))
                throw new InvalidOperationException("Un champ système ne possède pas de rôle stable.");
            var normalized = role == "agenda.startTime" && string.Equals(field.Label, "Heure", StringComparison.OrdinalIgnoreCase)
                ? field with { Label = "Heure début" }
                : role == "agenda.notes" && string.Equals(field.Label, "Compte rendu", StringComparison.OrdinalIgnoreCase)
                    ? field with { Label = "Summary" }
                    : field;
            if (role is "agenda.client" or "agenda.date" or "agenda.startTime" or "agenda.endTime" or
                "agenda.title" or "agenda.status" or "agenda.location" or "agenda.notes" or "system.required")
                required.Add(normalized);
            else if (role == "system.comments")
                comments.Add(normalized);
            else if (role == "system.documents")
                documents.Add(normalized);
            else
                throw new InvalidOperationException($"Le champ système {field.Id} possède un rôle non pris en charge.");
        }

        bool IsKnownField(DynamicFormTemplateField field) => roleByFieldId.ContainsKey(field.Id);

        var blocks = new List<DynamicFormTemplateBlock>
        {
            new(detailBlockId, "Informations obligatoires", 0,
                required.Select((field, index) => field with { DisplayOrder = index }).ToArray()),
            new(commentBlockId, "Commentaires", 1,
                comments.Select((field, index) => field with { DisplayOrder = index }).ToArray()),
            new(documentBlockId, "Documents / PJ", 2,
                documents.Select((field, index) => field with { DisplayOrder = index }).ToArray())
        };
        blocks.AddRange(otherBlocks.OrderBy(block => block.DisplayOrder)
            .Select(block => block with { DisplayOrder = blocks.Count }));

        var pages = (template.Pages ?? []).OrderBy(page => page.DisplayOrder).ToArray();
        var targetBlockIds = new HashSet<Guid> { detailBlockId, commentBlockId, documentBlockId };
        var normalizedPages = pages.Select((page, index) =>
        {
            var retainedItems = page.Items
                .Where(item => !(string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                                 item.FieldId is Guid fieldId && movedFieldIds.Contains(fieldId)) &&
                               !(string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                                 item.BlockId is Guid blockId && targetBlockIds.Contains(blockId)))
                .ToList();
            if (index == 0)
            {
                retainedItems.Insert(0, new DynamicFormTemplatePageItem("Block", documentBlockId, null, 2));
                retainedItems.Insert(0, new DynamicFormTemplatePageItem("Block", commentBlockId, null, 1));
                retainedItems.Insert(0, new DynamicFormTemplatePageItem("Block", detailBlockId, null, 0));
                var insertionOrder = 3;
                foreach (var customBlockId in generatedCustomBlockIds)
                    retainedItems.Insert(insertionOrder, new DynamicFormTemplatePageItem(
                        "Block", customBlockId, null, insertionOrder++));
            }
            return page with
            {
                Items = retainedItems.Select((item, itemIndex) => item with { DisplayOrder = itemIndex }).ToArray()
            };
        }).ToArray();

        await _structureRepository.ReplaceStructureAsync(
            template.Id, blocks, retainedStandaloneFields, normalizedPages, cancellationToken);
        return await _templateCatalog.GetByIdAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche rendez-vous n’a pas pu être relu après sa structuration.");
    }

    private Task<DynamicFormStructureField> AddFieldAsync(
        Guid templateId,
        Guid pageId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken) =>
        _structureRepository.AddStandaloneFieldAsync(templateId, pageId, label, fieldType, cancellationToken);
}

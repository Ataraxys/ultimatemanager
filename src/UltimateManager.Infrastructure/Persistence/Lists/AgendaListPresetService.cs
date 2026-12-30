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
            var existingTemplate = await EnsureAgendaRecordTemplateStructureAsync(existing.RecordTemplateId, cancellationToken);
            var existingFields = existingTemplate.Blocks.SelectMany(block => block.Fields)
                .Concat(existingTemplate.StandaloneFields ?? [])
                .GroupBy(field => field.Label, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

            // Upgrade only the untouched built-in five-column layout. A user's custom
            // visibility choices must never be overwritten when opening the list later.
            var existingDisplay = JsonSerializer.Deserialize<ListDisplayDefinition>(
                existing.DisplayDefinitionJson, JsonOptions);
            var legacyDefaultLabels = new[] { "Client", "Date rendez-vous", "Heure début", "Objet", "Statut" };
            var legacyDefaultIds = legacyDefaultLabels
                .Select(label => existingFields.TryGetValue(label, out var field) ? field.Id : Guid.Empty)
                .ToHashSet();
            if (existingDisplay is not null &&
                existingDisplay.Columns.Count == legacyDefaultIds.Count &&
                legacyDefaultIds.All(id => id != Guid.Empty &&
                    existingDisplay.Columns.Any(column => column.FieldDefinitionId == id)))
            {
                var upgradedColumns = existingDisplay.Columns.ToList();
                var optionalDefaults = new[] { "Lieu", "Compte rendu", "Commentaires" };
                foreach (var label in optionalDefaults)
                {
                    if (!existingFields.TryGetValue(label, out var field) ||
                        upgradedColumns.Any(column => column.FieldDefinitionId == field.Id))
                        continue;
                    upgradedColumns.Add(new ListDisplayColumn(
                        field.Id, label, upgradedColumns.Count, false));
                }

                if (upgradedColumns.Count != existingDisplay.Columns.Count)
                {
                    var upgradedDisplay = new ListDisplayDefinition(
                        existingDisplay.Version,
                        upgradedColumns,
                        existingDisplay.SortFieldKey,
                        existingDisplay.SortDescending)
                    {
                        MaxVisibleOccurrences = existingDisplay.MaxVisibleOccurrences
                    };
                    existing = await _listRepository.SaveAsync(existing with
                    {
                        DisplayDefinitionJson = JsonSerializer.Serialize(upgradedDisplay, JsonOptions),
                        UpdatedAt = DateTime.UtcNow
                    }, cancellationToken);
                }
            }

            if (existingFields.TryGetValue("Heure fin", out var existingEndTimeField))
            {
                var existingMappings = DeserializeFieldMappings(existing.FieldMappingsJson);
                if (!existingMappings.Any(mapping => mapping.FieldDefinitionId == existingEndTimeField.Id))
                {
                    existingMappings.Add(new ListFieldSourceMapping(existingEndTimeField.Id, "agenda.endTime", true));
                    existing = await _listRepository.SaveAsync(existing with
                    {
                        FieldMappingsJson = JsonSerializer.Serialize(existingMappings, JsonOptions),
                        UpdatedAt = DateTime.UtcNow
                    }, cancellationToken);
                }
            }
            return new ListPresetResult(existing, false);
        }

        var recordTemplate = (await _templateCatalog.GetAvailableAsync(cancellationToken))
            .FirstOrDefault(template =>
                string.Equals(template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase));

        if (recordTemplate is null)
            recordTemplate = await _templateRepository.CreateAsync("Fiche rendez-vous", "ListItem", cancellationToken);

        recordTemplate = await EnsureAgendaRecordTemplateStructureAsync(recordTemplate.Id, cancellationToken);

        var fields = recordTemplate.Blocks.SelectMany(block => block.Fields)
            .Concat(recordTemplate.StandaloneFields ?? [])
            .GroupBy(field => field.Label, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        DynamicFormTemplateField RequiredField(string label) =>
            fields.TryGetValue(label, out var field)
                ? field
                : throw new InvalidOperationException($"Le champ « {label} » est absent du modèle Fiche rendez-vous.");

        var clientField = RequiredField("Client");
        var dateField = RequiredField("Date rendez-vous");
        var startTimeField = RequiredField("Heure début");
        var endTimeField = RequiredField("Heure fin");
        var subjectField = RequiredField("Objet");
        var statusField = RequiredField("Statut");
        var locationField = RequiredField("Lieu");
        var reportField = RequiredField("Compte rendu");
        var commentsField = RequiredField("Commentaires");

        var display = new ListDisplayDefinition(
            1,
            [
                new ListDisplayColumn(clientField.Id, "Client", 0, true),
                new ListDisplayColumn(dateField.Id, "Date", 1, true),
                new ListDisplayColumn(startTimeField.Id, "Heure", 2, true),
                new ListDisplayColumn(subjectField.Id, "Objet", 3, true),
                new ListDisplayColumn(statusField.Id, "Statut", 4, true),
                new ListDisplayColumn(locationField.Id, "Lieu", 5, false),
                new ListDisplayColumn(reportField.Id, "Compte rendu", 6, false),
                new ListDisplayColumn(commentsField.Id, "Commentaires", 7, false)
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
            new(locationField.Id, "agenda.location", false)
        };

        var now = DateTime.UtcNow;
        var created = await _listRepository.SaveAsync(new ListDefinition(
            Guid.NewGuid(),
            _workspaceContext.WorkspaceId,
            "Historique agenda",
            "Historique des rendez-vous liés à la fiche, avec compte rendu, commentaires, documents et URL.",
            "agenda",
            JsonSerializer.Serialize(new AgendaListCriteria(ContactId: contactId), JsonOptions),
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

    private static List<ListFieldSourceMapping> DeserializeFieldMappings(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try { return JsonSerializer.Deserialize<List<ListFieldSourceMapping>>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private async Task<DynamicFormTemplate> EnsureAgendaRecordTemplateStructureAsync(
        Guid templateId,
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
            ("Compte rendu", FieldType.LongText),
            ("Commentaires", FieldType.LongText),
            ("Documents", FieldType.Document),
            ("URL", FieldType.Url)
        };
        var existingLabels = template.Blocks.SelectMany(block => block.Fields)
            .Concat(template.StandaloneFields ?? [])
            .Select(field => field.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var defaultField in defaultFields)
        {
            var hasLegacyStartTime = string.Equals(defaultField.Label, "Heure début", StringComparison.OrdinalIgnoreCase) &&
                                     existingLabels.Contains("Heure");
            if (existingLabels.Contains(defaultField.Label) || hasLegacyStartTime)
                continue;
            await AddFieldAsync(template.Id, pageId, defaultField.Label, defaultField.Type, cancellationToken);
        }

        template = await _templateCatalog.GetByIdAsync(template.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche rendez-vous est introuvable après initialisation.");

        var sourceLabels = new HashSet<string>(
            ["Client", "Date rendez-vous", "Heure", "Heure début", "Heure fin", "Objet", "Statut", "Lieu"],
            StringComparer.OrdinalIgnoreCase);
        var appointmentBlock = template.Blocks.FirstOrDefault(block =>
            string.Equals(block.Name, "Rendez-vous", StringComparison.OrdinalIgnoreCase));
        var notesBlock = template.Blocks.FirstOrDefault(block =>
            string.Equals(block.Name, "Compte rendu", StringComparison.OrdinalIgnoreCase));
        var appointmentBlockId = appointmentBlock?.Id ?? Guid.NewGuid();
        var notesBlockId = notesBlock?.Id ?? Guid.NewGuid();
        var appointmentFields = new List<DynamicFormTemplateField>();
        var notesFields = new List<DynamicFormTemplateField>();
        var preservedBlocks = new List<DynamicFormTemplateBlock>();

        foreach (var block in template.Blocks.OrderBy(block => block.DisplayOrder))
        {
            if (block.Id == appointmentBlockId || block.Id == notesBlockId)
            {
                foreach (var field in block.Fields)
                {
                    var normalizedField = string.Equals(field.Label, "Heure", StringComparison.OrdinalIgnoreCase)
                        ? field with { Label = "Heure début" }
                        : field;
                    if (sourceLabels.Contains(normalizedField.Label))
                        appointmentFields.Add(normalizedField);
                    else
                        notesFields.Add(normalizedField);
                }
                continue;
            }

            var retainedFields = new List<DynamicFormTemplateField>();
            foreach (var field in block.Fields)
            {
                var normalizedField = string.Equals(field.Label, "Heure", StringComparison.OrdinalIgnoreCase)
                    ? field with { Label = "Heure début" }
                    : field;
                if (sourceLabels.Contains(normalizedField.Label))
                    appointmentFields.Add(normalizedField);
                else
                    retainedFields.Add(normalizedField);
            }
            preservedBlocks.Add(block with { Fields = retainedFields });
        }

        foreach (var field in template.StandaloneFields ?? [])
        {
            var normalizedField = string.Equals(field.Label, "Heure", StringComparison.OrdinalIgnoreCase)
                ? field with { Label = "Heure début" }
                : field;
            if (sourceLabels.Contains(normalizedField.Label))
                appointmentFields.Add(normalizedField);
            else
                notesFields.Add(normalizedField);
        }

        var orderedAppointmentFields = appointmentFields
            .Select((field, index) => field with { DisplayOrder = index }).ToArray();
        var orderedNotesFields = notesFields
            .Select((field, index) => field with { DisplayOrder = index }).ToArray();
        var blocks = new List<DynamicFormTemplateBlock>
        {
            new(appointmentBlockId, "Rendez-vous", 0, orderedAppointmentFields),
            new(notesBlockId, "Compte rendu", 1, orderedNotesFields)
        };
        blocks.AddRange(preservedBlocks.OrderBy(block => block.DisplayOrder)
            .Select(block => block with { DisplayOrder = blocks.Count }));

        var pages = (template.Pages ?? []).OrderBy(page => page.DisplayOrder).ToArray();
        var targetBlockIds = new HashSet<Guid> { appointmentBlockId, notesBlockId };
        var normalizedPages = pages.Select((page, index) =>
        {
            var retainedItems = page.Items
                .Where(item => !string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                               !(string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                                 item.BlockId is Guid blockId && targetBlockIds.Contains(blockId)))
                .ToList();
            if (index == 0)
            {
                retainedItems.Insert(0, new DynamicFormTemplatePageItem("Block", notesBlockId, null, 1));
                retainedItems.Insert(0, new DynamicFormTemplatePageItem("Block", appointmentBlockId, null, 0));
            }
            return page with
            {
                Items = retainedItems.Select((item, itemIndex) => item with { DisplayOrder = itemIndex }).ToArray()
            };
        }).ToArray();

        await _structureRepository.ReplaceStructureAsync(
            template.Id, blocks, Array.Empty<DynamicFormTemplateField>(), normalizedPages, cancellationToken);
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

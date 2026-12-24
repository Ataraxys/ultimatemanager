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
            return new ListPresetResult(existing, false);

        var recordTemplate = (await _templateCatalog.GetAvailableAsync(cancellationToken))
            .FirstOrDefault(template =>
                string.Equals(template.Name, "Fiche rendez-vous", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(template.EntityType, "ListItem", StringComparison.OrdinalIgnoreCase));

        if (recordTemplate is null)
            recordTemplate = await _templateRepository.CreateAsync("Fiche rendez-vous", "ListItem", cancellationToken);

        var pageId = recordTemplate.Pages?.OrderBy(page => page.DisplayOrder).FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("Le modèle de fiche ne contient aucune page.");
        var existingFieldLabels = recordTemplate.Blocks.SelectMany(block => block.Fields)
            .Concat(recordTemplate.StandaloneFields ?? [])
            .Select(field => field.Label)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var defaultFields = new (string Label, FieldType Type)[]
        {
            ("Client", FieldType.ShortText),
            ("Date rendez-vous", FieldType.Date),
            ("Heure", FieldType.ShortText),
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

        foreach (var defaultField in defaultFields)
        {
            if (existingFieldLabels.Contains(defaultField.Label))
                continue;
            await AddFieldAsync(recordTemplate.Id, pageId, defaultField.Label, defaultField.Type, cancellationToken);
        }

        recordTemplate = await _templateCatalog.GetByIdAsync(recordTemplate.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche créé est introuvable.");

        // The default appointment sheet is built with the same page/block/field
        // structure as a client sheet. Existing field IDs are retained so saved
        // values survive the move from standalone fields into their default blocks.
        if (recordTemplate.Blocks.Count == 0)
        {
            var allFields = (recordTemplate.StandaloneFields ?? [])
                .OrderBy(field => field.DisplayOrder)
                .ToArray();
            var sourceLabels = new HashSet<string>(
                ["Client", "Date rendez-vous", "Heure", "Heure début", "Heure fin", "Objet", "Statut", "Lieu"],
                StringComparer.OrdinalIgnoreCase);
            var appointmentBlockId = Guid.NewGuid();
            var notesBlockId = Guid.NewGuid();
            var appointmentFields = allFields.Where(field => sourceLabels.Contains(field.Label))
                .Select((field, index) => field with { DisplayOrder = index }).ToArray();
            var notesFields = allFields.Where(field => !sourceLabels.Contains(field.Label))
                .Select((field, index) => field with { DisplayOrder = index }).ToArray();
            var blocks = new[]
            {
                new DynamicFormTemplateBlock(appointmentBlockId, "Rendez-vous", 0, appointmentFields),
                new DynamicFormTemplateBlock(notesBlockId, "Compte rendu", 1, notesFields)
            };
            var pages = (recordTemplate.Pages ?? [])
                .OrderBy(page => page.DisplayOrder)
                .Select((page, index) => index == 0
                    ? page with
                    {
                        Items = page.Items.Where(item => !string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase))
                            .Append(new DynamicFormTemplatePageItem("Block", appointmentBlockId, null, 0))
                            .Append(new DynamicFormTemplatePageItem("Block", notesBlockId, null, 1))
                            .ToArray()
                    }
                    : page)
                .ToArray();
            await _structureRepository.ReplaceStructureAsync(
                recordTemplate.Id, blocks, Array.Empty<DynamicFormTemplateField>(), pages, cancellationToken);
            recordTemplate = await _templateCatalog.GetByIdAsync(recordTemplate.Id, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle de fiche rendez-vous est introuvable après initialisation.");
        }

        var fields = recordTemplate.Blocks.SelectMany(block => block.Fields)
            .Concat(recordTemplate.StandaloneFields ?? [])
            .ToDictionary(field => field.Label, StringComparer.OrdinalIgnoreCase);

        DynamicFormTemplateField RequiredField(string label) =>
            fields.TryGetValue(label, out var field)
                ? field
                : throw new InvalidOperationException($"Le champ « {label} » est absent du modèle Fiche rendez-vous.");

        var clientField = RequiredField("Client");
        var dateField = RequiredField("Date rendez-vous");
        var timeField = RequiredField("Heure");
        var startTimeField = RequiredField("Heure début");
        var endTimeField = RequiredField("Heure fin");
        var subjectField = RequiredField("Objet");
        var statusField = RequiredField("Statut");
        var locationField = RequiredField("Lieu");

        var display = new ListDisplayDefinition(
            1,
            [
                new ListDisplayColumn(clientField.Id, "Client", 0, false),
                new ListDisplayColumn(dateField.Id, "Date", 1, true),
                new ListDisplayColumn(startTimeField.Id, "Heure début", 2, true),
                new ListDisplayColumn(endTimeField.Id, "Heure fin", 3, true),
                new ListDisplayColumn(subjectField.Id, "Objet", 4, true),
                new ListDisplayColumn(statusField.Id, "Statut", 5, true)
            ],
            "agenda.startAt",
            true);

        var mappings = new List<ListFieldSourceMapping>
        {
            new(clientField.Id, "agenda.client", false),
            new(dateField.Id, "agenda.date", true),
            new(timeField.Id, "agenda.time", false),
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

    private Task<DynamicFormStructureField> AddFieldAsync(
        Guid templateId,
        Guid pageId,
        string label,
        FieldType fieldType,
        CancellationToken cancellationToken) =>
        _structureRepository.AddStandaloneFieldAsync(templateId, pageId, label, fieldType, cancellationToken);
}

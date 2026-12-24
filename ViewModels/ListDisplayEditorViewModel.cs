using System.Collections.ObjectModel;
using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ListDisplayEditorViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IListPresetService _presetService;
    private readonly IListRepository _listRepository;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;
    private readonly IAutomaticBackupService _automaticBackupService;
    private ListDefinition? _list;
    private Guid _contactId;

    public ListDisplayEditorViewModel(
        IListPresetService presetService,
        IListRepository listRepository,
        IDynamicFormTemplateCatalog templateCatalog,
        IAutomaticBackupService automaticBackupService)
    {
        _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
        _automaticBackupService = automaticBackupService ?? throw new ArgumentNullException(nameof(automaticBackupService));
    }

    public ObservableCollection<ListDisplayFieldItem> Fields { get; } = [];
    public ObservableCollection<ListTemplateChoice> AvailableTemplates { get; } = [];

    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private bool saveAsTemplate;
    [ObservableProperty] private bool saveAsNewTemplate;
    [ObservableProperty] private string templateName = "Historique agenda";
    [ObservableProperty] private bool includeCancelled;
    [ObservableProperty] private bool onlyPast;
    [ObservableProperty] private bool onlyFuture;
    [ObservableProperty] private bool hasStartDate;
    [ObservableProperty] private DateTime startDate = DateTime.Today;
    [ObservableProperty] private bool hasEndDate;
    [ObservableProperty] private DateTime endDate = DateTime.Today;
    [ObservableProperty] private string statusMessage = string.Empty;
    [ObservableProperty] private ListTemplateChoice? selectedTemplate;
    [ObservableProperty] private int maxVisibleOccurrences = 3;
    [ObservableProperty] private bool isCriteriaExpanded;
    public string CriteriaToggleLabel => IsCriteriaExpanded ? "Masquer les filtres" : "Filtres avancés";

    partial void OnIsCriteriaExpandedChanged(bool value) =>
        OnPropertyChanged(nameof(CriteriaToggleLabel));

    public IReadOnlyList<int> VisibleOccurrenceChoices { get; } = [1, 3, 5, 10, 20];

    public Guid RecordTemplateId => _list?.RecordTemplateId ?? Guid.Empty;

    public async Task LoadAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        try
        {
            IsLoading = true;
            _contactId = contactId;
            StatusMessage = string.Empty;
            _list = (await _presetService.GetOrCreateAgendaHistoryAsync(contactId, cancellationToken)).Definition;
            var savedDisplay = JsonSerializer.Deserialize<ListDisplayDefinition>(_list.DisplayDefinitionJson, JsonOptions);
            MaxVisibleOccurrences = Math.Clamp(savedDisplay?.MaxVisibleOccurrences ?? 3, 1, 50);
            TemplateName = _list.Name;
            SaveAsNewTemplate = false;
            LoadCriteria(_list.CriteriaJson);
            AvailableTemplates.Clear();
            foreach (var template in (await _listRepository.GetTemplatesAsync(cancellationToken))
                         .Where(template => string.Equals(template.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase))
                         .OrderBy(template => template.Name))
                AvailableTemplates.Add(new ListTemplateChoice(template.Id, template.Name, template.Description));

            SelectedTemplate = null;
            await LoadFieldsAsync(cancellationToken);
        }
        catch (JsonException exception)
        {
            StatusMessage = "La configuration d’affichage de la liste est invalide.";
            throw new InvalidOperationException(StatusMessage, exception);
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task ApplySelectedTemplateAsync(CancellationToken cancellationToken = default)
    {
        if (_list is null || SelectedTemplate is null)
            return;

        var template = await _listRepository.GetTemplateAsync(SelectedTemplate.Id, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle sélectionné n’existe plus.");
        if (!string.Equals(template.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ce modèle n’est pas compatible avec la source Agenda.");

        var criteria = JsonNode.Parse(string.IsNullOrWhiteSpace(template.CriteriaJson) ? "{}" : template.CriteriaJson)
            as JsonObject ?? new JsonObject();
        criteria["contactId"] = _contactId.ToString("D");

        _list = _list with
        {
            DataSourceKey = template.DataSourceKey,
            CriteriaJson = criteria.ToJsonString(JsonOptions),
            RecordTemplateId = template.RecordTemplateId,
            DisplayDefinitionJson = template.DisplayDefinitionJson,
            FieldMappingsJson = template.FieldMappingsJson,
            SavedTemplateId = template.Id
        };
        LoadCriteria(_list.CriteriaJson);
        TemplateName = template.Name;
        SaveAsTemplate = false;
        SaveAsNewTemplate = false;
        await LoadFieldsAsync(cancellationToken);
        StatusMessage = $"Modèle « {template.Name} » appliqué. Enregistrez pour confirmer.";
    }

    public void MoveField(Guid fieldDefinitionId, int offset)
    {
        if (offset is not (-1 or 1))
            throw new ArgumentOutOfRangeException(nameof(offset));

        var ordered = Fields.Where(field => field.IsVisible)
            .OrderBy(field => field.DisplayOrder).ToList();
        var index = ordered.FindIndex(field => field.FieldDefinitionId == fieldDefinitionId);
        var target = index + offset;
        if (index < 0 || target < 0 || target >= ordered.Count)
            return;

        (ordered[index].DisplayOrder, ordered[target].DisplayOrder) =
            (ordered[target].DisplayOrder, ordered[index].DisplayOrder);

        var reordered = ordered.Concat(Fields.Where(field => !field.IsVisible)
            .OrderBy(field => field.DisplayOrder)).ToArray();
        Fields.Clear();
        foreach (var field in reordered)
            Fields.Add(field);
    }

    public async Task SaveAsync(CancellationToken cancellationToken = default)
    {
        if (_list is null)
            throw new InvalidOperationException("La liste n’a pas été chargée.");

        var visibleFields = Fields.Where(field => field.IsVisible)
            .OrderBy(field => field.DisplayOrder)
            .ThenBy(field => field.Label, StringComparer.CurrentCultureIgnoreCase)
            .Select((field, index) => new ListDisplayColumn(
                field.FieldDefinitionId,
                field.Label,
                index,
                field.IsRequired))
            .ToArray();

        if (visibleFields.Length == 0)
            throw new InvalidOperationException("Sélectionnez au moins une colonne à afficher.");

        if (SaveAsTemplate && string.IsNullOrWhiteSpace(TemplateName))
            throw new InvalidOperationException("Donnez un nom au modèle réutilisable.");

        try
        {
            IsSaving = true;
            var current = JsonSerializer.Deserialize<ListDisplayDefinition>(_list.DisplayDefinitionJson, JsonOptions);
            var display = new ListDisplayDefinition(
                1,
                visibleFields,
                current?.SortFieldKey ?? "agenda.startAt",
                current?.SortDescending ?? true)
            {
                MaxVisibleOccurrences = Math.Clamp(MaxVisibleOccurrences, 1, 50)
            };
            var previousCriteria = JsonSerializer.Deserialize<AgendaListCriteria>(_list.CriteriaJson, JsonOptions)
                ?? new AgendaListCriteria(ContactId: _contactId);
            if (HasStartDate && HasEndDate && StartDate.Date > EndDate.Date)
                throw new InvalidOperationException("La date de début doit précéder la date de fin.");

            var criteria = previousCriteria with
            {
                IncludeCancelled = IncludeCancelled,
                OnlyPast = OnlyPast,
                OnlyFuture = OnlyFuture,
                StartAtOrAfter = HasStartDate ? StartDate.Date : null,
                StartAtBefore = HasEndDate ? EndDate.Date.AddDays(1) : null,
                ContactId = _contactId
            };
            var updated = _list with
            {
                CriteriaJson = JsonSerializer.Serialize(criteria, JsonOptions),
                DisplayDefinitionJson = JsonSerializer.Serialize(display, JsonOptions),
                SavedTemplateId = SaveAsTemplate && SaveAsNewTemplate ? null : _list.SavedTemplateId
            };
            _list = await _listRepository.SaveAsync(
                updated,
                SaveAsTemplate,
                string.IsNullOrWhiteSpace(TemplateName) ? null : TemplateName.Trim(),
                cancellationToken,
                createNewTemplate: SaveAsNewTemplate);
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
            StatusMessage = SaveAsTemplate
                ? "Affichage enregistré et modèle réutilisable sauvegardé."
                : "Affichage enregistré.";
            if (SaveAsTemplate && _list.SavedTemplateId is Guid templateId)
            {
                var savedTemplate = await _listRepository.GetTemplateAsync(templateId, cancellationToken);
                if (savedTemplate is not null &&
                    !AvailableTemplates.Any(item => item.Id == templateId))
                    AvailableTemplates.Add(new ListTemplateChoice(savedTemplate.Id, savedTemplate.Name, savedTemplate.Description));
            }
        }
        finally
        {
            IsSaving = false;
        }
    }

    partial void OnOnlyPastChanged(bool value)
    {
        if (value && OnlyFuture)
            OnlyFuture = false;
    }

    partial void OnOnlyFutureChanged(bool value)
    {
        if (value && OnlyPast)
            OnlyPast = false;
    }

    private void LoadCriteria(string? criteriaJson)
    {
        var criteria = JsonSerializer.Deserialize<AgendaListCriteria>(
            string.IsNullOrWhiteSpace(criteriaJson) ? "{}" : criteriaJson, JsonOptions)
            ?? new AgendaListCriteria(ContactId: _contactId);
        IncludeCancelled = criteria.IncludeCancelled;
        OnlyPast = criteria.OnlyPast;
        OnlyFuture = criteria.OnlyFuture;
        HasStartDate = criteria.StartAtOrAfter.HasValue;
        StartDate = criteria.StartAtOrAfter?.Date ?? DateTime.Today;
        HasEndDate = criteria.StartAtBefore.HasValue;
        EndDate = criteria.StartAtBefore?.Date.AddDays(-1) ?? DateTime.Today;
    }

    private async Task LoadFieldsAsync(CancellationToken cancellationToken)
    {
        if (_list is null)
            return;
        var template = await _templateCatalog.GetByIdAsync(_list.RecordTemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche associé est introuvable.");
        var display = JsonSerializer.Deserialize<ListDisplayDefinition>(_list.DisplayDefinitionJson, JsonOptions)
            ?? new ListDisplayDefinition(1, [], null, true);
        var selected = display.Columns.ToDictionary(column => column.FieldDefinitionId);

        Fields.Clear();
        var allFields = template.Blocks.SelectMany(block => block.Fields)
            .Concat(template.StandaloneFields ?? [])
            .OrderBy(field => field.DisplayOrder)
            .ToArray();
        foreach (var field in allFields)
        {
            selected.TryGetValue(field.Id, out var column);
            Fields.Add(new ListDisplayFieldItem
            {
                FieldDefinitionId = field.Id,
                Label = field.Label,
                FieldTypeLabel = field.FieldType.ToString(),
                IsVisible = column is not null,
                IsRequired = column?.Required == true && IsSupportedRequiredType(field.FieldType),
                DisplayOrder = column?.DisplayOrder ?? field.DisplayOrder
            });
        }

        OnPropertyChanged(nameof(RecordTemplateId));
    }

    private static bool IsSupportedRequiredType(FieldType type) =>
        type is FieldType.ShortText or FieldType.LongText or FieldType.Number or FieldType.Date or
            FieldType.Email or FieldType.Url or FieldType.Comment;
}

public sealed record ListTemplateChoice(Guid Id, string Name, string Description);

public partial class ListDisplayFieldItem : ObservableObject
{
    public Guid FieldDefinitionId { get; init; }
    public string Label { get; init; } = string.Empty;
    public string FieldTypeLabel { get; init; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsRequiredEnabled => IsVisible && Enum.TryParse<FieldType>(FieldTypeLabel, out var type) &&
        IsSupportedRequiredType(type);

    [ObservableProperty] private bool isVisible;
    [ObservableProperty] private bool isRequired;

    partial void OnIsVisibleChanged(bool value) => OnPropertyChanged(nameof(IsRequiredEnabled));

    private static bool IsSupportedRequiredType(FieldType type) =>
        type is FieldType.ShortText or FieldType.LongText or FieldType.Number or FieldType.Date or
            FieldType.Email or FieldType.Url or FieldType.Comment;
}

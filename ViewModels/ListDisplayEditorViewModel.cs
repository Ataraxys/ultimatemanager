using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Application.Abstractions;

namespace UltimateManager.ViewModels;

public partial class ListDisplayEditorViewModel : ObservableObject
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IListPresetService _presetService;
    private readonly IListRepository _listRepository;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;
    private ListDefinition? _list;

    public ListDisplayEditorViewModel(
        IListPresetService presetService,
        IListRepository listRepository,
        IDynamicFormTemplateCatalog templateCatalog)
    {
        _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
    }

    public ObservableCollection<ListDisplayFieldItem> Fields { get; } = [];

    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private bool isSaving;
    [ObservableProperty] private bool saveAsTemplate;
    [ObservableProperty] private string statusMessage = string.Empty;

    public Guid RecordTemplateId => _list?.RecordTemplateId ?? Guid.Empty;

    public async Task LoadAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        try
        {
            IsLoading = true;
            StatusMessage = string.Empty;
            _list = await _presetService.GetOrCreateAgendaHistoryAsync(contactId, cancellationToken);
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
                    IsRequired = column?.Required ?? false,
                    DisplayOrder = column?.DisplayOrder ?? field.DisplayOrder
                });
            }

            OnPropertyChanged(nameof(RecordTemplateId));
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

        try
        {
            IsSaving = true;
            var current = JsonSerializer.Deserialize<ListDisplayDefinition>(_list.DisplayDefinitionJson, JsonOptions);
            var display = new ListDisplayDefinition(
                1,
                visibleFields,
                current?.SortFieldKey ?? "agenda.startAt",
                current?.SortDescending ?? true);
            var updated = _list with { DisplayDefinitionJson = JsonSerializer.Serialize(display, JsonOptions) };
            _list = await _listRepository.SaveAsync(updated, SaveAsTemplate, cancellationToken: cancellationToken);
            StatusMessage = SaveAsTemplate
                ? "Affichage enregistré et modèle réutilisable sauvegardé."
                : "Affichage enregistré.";
        }
        finally
        {
            IsSaving = false;
        }
    }
}

public partial class ListDisplayFieldItem : ObservableObject
{
    public Guid FieldDefinitionId { get; init; }
    public string Label { get; init; } = string.Empty;
    public string FieldTypeLabel { get; init; } = string.Empty;
    public int DisplayOrder { get; set; }

    [ObservableProperty] private bool isVisible;
    [ObservableProperty] private bool isRequired;
}

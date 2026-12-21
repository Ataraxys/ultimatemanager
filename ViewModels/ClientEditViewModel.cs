using System.ComponentModel.DataAnnotations;
using System.ComponentModel;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientEditViewModel(
    IClientService clientService,
    IMapProvider mapProvider,
    IClientDynamicFormEditingService dynamicFormService,
    IClientTemplateAssignmentService templateAssignmentService,
    ClientDynamicRecordViewModel dynamicRecordViewModel) : ObservableValidator
{
    private readonly IClientService _clientService = clientService;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IClientDynamicFormEditingService _dynamicFormService = dynamicFormService;
    private readonly IClientTemplateAssignmentService _templateAssignmentService = templateAssignmentService;
    private readonly ClientDynamicRecordViewModel _dynamicRecordViewModel = dynamicRecordViewModel;
    private Guid _clientId;
    private DateTime _createdAt;
    private bool _isExistingClient;
    private Guid _workingTemplateId;
    private Guid _sourceTemplateId;
    private bool _templateSelectionLoaded;
    private bool _structureEditing;
    private bool _historyEventsSubscribed;

    private void EnsureStructureHistorySubscription()
    {
        if (_historyEventsSubscribed) return;
        _dynamicRecordViewModel.StructureHistoryChanged += OnStructureHistoryChanged;
        _historyEventsSubscribed = true;
    }

    private void OnStructureHistoryChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }
    private CancellationTokenSource? _autoSaveCts;
    private CancellationTokenSource? _coreAutoSaveCts;
    private bool _isLoadingClient;
    private bool _coreAutoSavePending;
    private readonly SemaphoreSlim _coreSaveGate = new(1, 1);
    private readonly HashSet<DynamicRecordFieldItem> _observedFields = [];
    private static readonly HashSet<string> AutoSaveProperties =
    [
        nameof(DynamicRecordFieldItem.Value),
        nameof(DynamicRecordFieldItem.BooleanValue),
        nameof(DynamicRecordFieldItem.DateValue),
        nameof(DynamicRecordFieldItem.IsDateSet),
        nameof(DynamicRecordFieldItem.PhoneNumber),
        nameof(DynamicRecordFieldItem.CountryCode),
        nameof(DynamicRecordFieldItem.IsPrimaryPhone),
        nameof(DynamicRecordFieldItem.Address),
        nameof(DynamicRecordFieldItem.Latitude),
        nameof(DynamicRecordFieldItem.Longitude),
        nameof(DynamicRecordFieldItem.DocumentPath)
    ];

    public string AutoSaveStatus { get; private set; } = string.Empty;
    public bool HasAutoSaveError => AutoSaveStatus.StartsWith("Échec", StringComparison.Ordinal);
    public bool IsSaving { get; private set; }

    // Expose le regroupement d'opérations structurelles au code-behind de la page.
    public IDisposable BeginStructureChange() => _dynamicRecordViewModel.BeginStructureChange();

    public bool IsEditing => _isExistingClient;

    public bool IsNewClient => !_isExistingClient;

    public bool IsStructureEditing => !_isExistingClient || _structureEditing;

    // New contacts must be buildable and fillable in one pass. Existing contacts keep
    // structure editing separate from value editing.
    public bool CanEditFieldValues =>
        !_isExistingClient || !_structureEditing || EditableDynamicBlocks.Any(block => block.IsUnlocked);

    public bool IsExistingStructureEditing => _isExistingClient && _structureEditing;

    public bool IsIdentityEditable => !_isExistingClient || !_structureEditing;

    public bool IsTemplateSelectionLoaded => _templateSelectionLoaded;

    public Guid ClientId => _clientId;

    public ObservableCollection<EntityTemplate> Templates { get; } = [];

    public EntityTemplate EmptyTemplate { get; } = new()
    {
        Id = Guid.Empty,
        Name = "Fiche de départ"
    };

    private readonly Dictionary<Guid, string> _templatePreviews = [];

    private EntityTemplate? _selectedTemplate;

    public EntityTemplate? SelectedTemplate
    {
        get => _selectedTemplate;
        set
        {
            if (SetProperty(ref _selectedTemplate, value))
            {
                OnPropertyChanged(nameof(SelectedTemplateId));
                OnPropertyChanged(nameof(SelectedTemplatePreview));
            }
        }
    }

    public async Task CancelStructureEditingAsync(CancellationToken cancellationToken = default)
    {
        if (!_isExistingClient || !_structureEditing)
            return;

        await _dynamicRecordViewModel.CancelStructureDraftAsync(cancellationToken);
        _structureEditing = false;
        SelectedTemplate = Templates.FirstOrDefault(template => template.Id == _workingTemplateId);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(IsStructureEditing));
        OnPropertyChanged(nameof(IsExistingStructureEditing));
        OnPropertyChanged(nameof(CanEditFieldValues));
        OnPropertyChanged(nameof(IsIdentityEditable));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
    }

    public void CancelDraft()
    {
        if (_isExistingClient)
        {
            return;
        }

        _dynamicRecordViewModel.ResetDraft();
        _workingTemplateId = Guid.Empty;
        _sourceTemplateId = Guid.Empty;
        _templateSelectionLoaded = false;
        SelectedTemplate = null;
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(IsTemplateSelectionLoaded));
    }

    public Guid SelectedTemplateId => _workingTemplateId != Guid.Empty
        ? _workingTemplateId
        : SelectedTemplate?.Id ?? Guid.Empty;

    public IReadOnlyList<DynamicRecordBlockItem> EditableDynamicBlocks
    {
        get
        {
            var blocks = _dynamicRecordViewModel.DisplayBlocks;
            foreach (var block in blocks)
                block.IsStructureEditing = IsStructureEditing;
            return blocks;
        }
    }

    public IReadOnlyList<FieldPaletteItem> FieldPaletteItems { get; } =
    [
        new("Texte court", FieldType.ShortText), new("Texte long", FieldType.LongText),
        new("Nombre", FieldType.Number), new("Date", FieldType.Date),
        new("Téléphone", FieldType.Phone), new("Adresse", FieldType.Address),
        new("GPS", FieldType.GeoPoint), new("E-mail", FieldType.Email),
        new("URL", FieldType.Url), new("Case à cocher", FieldType.Checkbox),
        new("Liste", FieldType.Dropdown), new("Commentaire", FieldType.Comment),
        new("Document", FieldType.Document), new("Rendez-vous", FieldType.Meetings)
    ];

    public IReadOnlyList<DynamicFormTemplatePage> Pages => _dynamicRecordViewModel.Pages;

    public bool CanUndoStructure => _dynamicRecordViewModel.CanUndoStructure;
    public bool CanRedoStructure => _dynamicRecordViewModel.CanRedoStructure;

    public bool UndoStructure()
    {
        var changed = _dynamicRecordViewModel.UndoStructure();
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        return changed;
    }

    public bool RedoStructure()
    {
        var changed = _dynamicRecordViewModel.RedoStructure();
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        return changed;
    }

    public Guid SelectedPageId => _dynamicRecordViewModel.SelectedPageId;

    public string SelectedTemplatePreview => SelectedTemplate is null
        ? string.Empty
        : _templatePreviews.GetValueOrDefault(SelectedTemplate.Id, "Aucun champ défini");

    public string? IdentityError => GetErrors(nameof(Identity)).FirstOrDefault()?.ErrorMessage;

    [ObservableProperty]
    private string validationError = string.Empty;

    [ObservableProperty]
    [NotifyDataErrorInfo]
    [Required(ErrorMessage = "L’identité est obligatoire.")]
    private string identity = string.Empty;

    [ObservableProperty]
    private string tagsText = string.Empty;

    [ObservableProperty]
    private string phoneNumber = string.Empty;

    [ObservableProperty]
    private string? email;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string postalCode = string.Empty;

    [ObservableProperty]
    private string city = string.Empty;

    [ObservableProperty]
    private string country = string.Empty;

    [ObservableProperty]
    private string? latitude;

    [ObservableProperty]
    private string? longitude;

    [ObservableProperty]
    private string comment = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    public void Load(Client? client, bool structureEditing = false)
    {
        _isLoadingClient = true;
        _isExistingClient = client is not null;
        _structureEditing = structureEditing;
        _clientId = client?.Id ?? Guid.NewGuid();
        _createdAt = client?.CreatedAt ?? DateTime.UtcNow;
        _workingTemplateId = Guid.Empty;
        _sourceTemplateId = Guid.Empty;
        _templateSelectionLoaded = false;

        Identity = client?.FullName ?? string.Empty;
        TagsText = string.Join(", ", ParseTags(client?.TagsJson));
        PhoneNumber = client?.PhoneNumber ?? string.Empty;
        Email = client?.Email;
        Address = client?.Address ?? string.Empty;
        PostalCode = client?.PostalCode ?? string.Empty;
        City = client?.City ?? string.Empty;
        Country = client?.Country ?? string.Empty;
        Latitude = client?.Latitude?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Longitude = client?.Longitude?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Comment = client?.Comment ?? string.Empty;
        ClearErrors();
        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(IsNewClient));
        OnPropertyChanged(nameof(IsStructureEditing));
        OnPropertyChanged(nameof(CanEditFieldValues));
        OnPropertyChanged(nameof(IsExistingStructureEditing));
        OnPropertyChanged(nameof(IsIdentityEditable));
        OnPropertyChanged(nameof(ClientId));
        OnPropertyChanged(nameof(IdentityError));
        OnPropertyChanged(nameof(IsTemplateSelectionLoaded));
        _isLoadingClient = false;
    }

    partial void OnIdentityChanged(string value) => ScheduleCoreAutoSave();
    partial void OnTagsTextChanged(string value) => ScheduleCoreAutoSave();
    partial void OnPhoneNumberChanged(string value) => ScheduleCoreAutoSave();
    partial void OnEmailChanged(string? value) => ScheduleCoreAutoSave();
    partial void OnAddressChanged(string value) => ScheduleCoreAutoSave();
    partial void OnPostalCodeChanged(string value) => ScheduleCoreAutoSave();
    partial void OnCityChanged(string value) => ScheduleCoreAutoSave();
    partial void OnCountryChanged(string value) => ScheduleCoreAutoSave();
    partial void OnLatitudeChanged(string? value) => ScheduleCoreAutoSave();
    partial void OnLongitudeChanged(string? value) => ScheduleCoreAutoSave();
    partial void OnCommentChanged(string value) => ScheduleCoreAutoSave();

    private void ScheduleCoreAutoSave()
    {
        if (!_isExistingClient || _isLoadingClient)
            return;

        _coreAutoSaveCts?.Cancel();
        _coreAutoSaveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _coreAutoSaveCts = cts;
        _coreAutoSavePending = true;
        AutoSaveStatus = "Modifications en cours…";
        OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
        _ = SaveCoreFieldsAfterPauseAsync(cts);
    }

    private async Task SaveCoreFieldsAfterPauseAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(750, cts.Token);
            await _coreSaveGate.WaitAsync(cts.Token);
            try
            {
                if (!ReferenceEquals(_coreAutoSaveCts, cts))
                    return;
                if (string.IsNullOrWhiteSpace(Identity) ||
                    !TryParseCoordinate(Latitude, out var latitude) ||
                    !TryParseCoordinate(Longitude, out var longitude))
                    throw new InvalidOperationException("Vérifiez l’identité et les coordonnées GPS.");

                await _clientService.UpdateAsync(CreateClient(latitude, longitude));
                if (ReferenceEquals(_coreAutoSaveCts, cts))
                {
                    _coreAutoSavePending = false;
                    AutoSaveStatus = "Enregistré automatiquement";
                }
            }
            finally
            {
                _coreSaveGate.Release();
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested) { }
        catch
        {
            AutoSaveStatus = "Échec de sauvegarde — vérifiez les données";
        }
        finally
        {
            OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
            if (ReferenceEquals(_coreAutoSaveCts, cts))
                _coreAutoSaveCts = null;
            cts.Dispose();
        }
    }

    public async Task LoadTemplateSelectionAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        EnsureStructureHistorySubscription();
        // The full template catalog is only needed when the user can change structure.
        // Content-only editing loads the single assigned template below instead.
        var templates = _structureEditing || !_isExistingClient
            ? await _dynamicFormService.GetTemplatesAsync(cancellationToken)
            : Array.Empty<TemplateDefinition>();
        Templates.Clear();
        if (!_isExistingClient)
            Templates.Add(EmptyTemplate);
        _templatePreviews.Clear();
        _templatePreviews[EmptyTemplate.Id] = "Les coordonnées et l’identité sont gérées séparément des blocs.";
        foreach (var template in templates)
        {
            Templates.Add(template.Template);
            _templatePreviews[template.Template.Id] = string.Join(", ", template.Blocks.Select(block =>
                $"{block.Block.Name} ({block.Fields.Count} champ{(block.Fields.Count > 1 ? "s" : string.Empty)})"));
        }

        EntityTemplate? selected = null;
        EntityRecordModel? existingRecord = null;
        if (_isExistingClient)
        {
            existingRecord = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken);
            if (existingRecord is null)
            {
                await _dynamicFormService.EnsureClientTemplateAsync(
                    clientId,
                    Guid.Empty,
                    cancellationToken);
                existingRecord = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken);
            }

            if (existingRecord is not null)
            {
                selected = Templates.FirstOrDefault(template => template.Id == existingRecord.Record.TemplateId);
            }
        }

        if (_isExistingClient)
        {
            if (existingRecord is null)
            {
                throw new InvalidOperationException("La fiche dynamique du client n’a pas pu être initialisée.");
            }

            _workingTemplateId = existingRecord.Record.TemplateId;
            var selectedDefinition = templates.FirstOrDefault(item => item.Template.Id == existingRecord.Record.TemplateId)
                ?? await _dynamicFormService.GetTemplateAsync(existingRecord.Record.TemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
            if (_structureEditing)
                await _dynamicRecordViewModel.LoadStructureDraftAsync(existingRecord, selectedDefinition, cancellationToken);
            else
                await _dynamicRecordViewModel.LoadAsync(existingRecord, selectedDefinition, cancellationToken);
            SelectedTemplate = selected;
        }
        else
        {
            SelectedTemplate = EmptyTemplate;
            await PrepareWorkingTemplateAsync(SelectedTemplate, cancellationToken);
        }
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(SelectedTemplatePreview));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        ObserveDynamicFields();
        _templateSelectionLoaded = true;
        OnPropertyChanged(nameof(IsTemplateSelectionLoaded));
    }

    public async Task SelectTemplateAsync(EntityTemplate? template, CancellationToken cancellationToken = default)
    {
        if (template is null) return;

        if (!_isExistingClient)
        {
            await PrepareWorkingTemplateAsync(template, cancellationToken);
            return;
        }

        if (!_structureEditing || template.Id == Guid.Empty || template.OwnerEntityId is not null)
            return;

        // Persist the current contact values before replacing its private structure.
        if (!await _dynamicRecordViewModel.SaveAsync(cancellationToken, persistAllValues: true))
            throw new InvalidOperationException("Les valeurs actuelles de la fiche n’ont pas pu être sauvegardées.");

        await _templateAssignmentService.ApplyTemplateToClientsAsync(template.Id, [_clientId], cancellationToken);
        await _dynamicRecordViewModel.SaveBackupAfterChangeAsync(cancellationToken);
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(_clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche du contact n’a pas pu être rechargée.");

        _workingTemplateId = record.Record.TemplateId;
        _sourceTemplateId = template.Id;
        await _dynamicRecordViewModel.LoadAsync(record, cancellationToken);
        SelectedTemplate = template;
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(SelectedTemplatePreview));
        ObserveDynamicFields();
    }

    private async Task PrepareWorkingTemplateAsync(EntityTemplate template, CancellationToken cancellationToken)
    {
        var source = template.Id == Guid.Empty
            ? CreateStarterTemplate()
            : await _dynamicFormService.GetTemplateAsync(template.Id, cancellationToken)
                ?? throw new InvalidOperationException("Le template sélectionné n’existe plus.");
        _sourceTemplateId = template.Id;
        _workingTemplateId = template.Id;
        await _dynamicRecordViewModel.LoadDraftAsync(source, cancellationToken);
        OnPropertyChanged(nameof(SelectedTemplateId));
    }

    private static TemplateDefinition CreateStarterTemplate()
    {
        var addressBlockId = Guid.NewGuid();
        var meetingsBlockId = Guid.NewGuid();
        return new TemplateDefinition
        {
            Template = new EntityTemplate { Id = Guid.Empty, Name = "Fiche de départ", EntityType = "Client" },
            Blocks =
            [
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition { Id = addressBlockId, Name = "Adresse", DisplayOrder = 0 },
                    Fields =
                    [
                        new FieldDefinition
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = addressBlockId,
                            Label = "Adresse",
                            FieldType = FieldType.Address,
                            DisplayOrder = 0
                        }
                    ]
                },
                new BlockDefinitionModel
                {
                    Block = new BlockDefinition { Id = meetingsBlockId, Name = "Rendez-vous", DisplayOrder = 1 },
                    Fields =
                    [
                        new FieldDefinition
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = meetingsBlockId,
                            Label = "Agenda",
                            FieldType = FieldType.Meetings,
                            DisplayOrder = 0
                        }
                    ]
                }
            ]
        };
    }

    public async Task<bool> SaveNewClientAsync(CancellationToken cancellationToken = default)
    {
        if (_isExistingClient || !ValidateForSave() || IsBusy ||
            !TryParseCoordinate(Latitude, out var latitudeValue) ||
            !TryParseCoordinate(Longitude, out var longitudeValue))
        {
            return false;
        }

        var client = CreateClient(latitudeValue, longitudeValue);
        try
        {
            IsBusy = true;
            var draft = _dynamicRecordViewModel.CaptureDraftTemplate($"Fiche de {_clientId:N}");
            var createdRecord = await _dynamicFormService.CreateClientWithDraftAsync(
                client,
                draft,
                _dynamicRecordViewModel.CaptureDraftValues(),
                cancellationToken);
            _isExistingClient = true;
            _workingTemplateId = Guid.Empty;
            await _dynamicRecordViewModel.LoadAsync(_clientId, createdRecord.Record.TemplateId, cancellationToken);
            OnPropertyChanged(nameof(IsEditing));
            OnPropertyChanged(nameof(IsNewClient));
            OnPropertyChanged(nameof(ClientId));
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task RefreshMeetingsAsync(CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.RefreshMeetingsAsync(cancellationToken);

    public async Task<DynamicRecordBlockItem> AddBlockAsync(string? name, CancellationToken cancellationToken = default)
    {
        var block = await _dynamicRecordViewModel.AddBlockAsync(name, cancellationToken);
        await PlaceBlockOnSelectedPageAsync(block, cancellationToken);
        ObserveDynamicFields();
        return block;
    }

    public async Task AddBlockAfterAsync(string name, string? anchorItemType, Guid? anchorItemId, CancellationToken cancellationToken = default)
    {
        var block = await _dynamicRecordViewModel.AddBlockAsync(name, cancellationToken);
        await PlaceBlockOnSelectedPageAsync(block, cancellationToken);
        await MoveNewBlockAfterItemAsync(block, anchorItemType, anchorItemId, cancellationToken);
        ObserveDynamicFields();
    }

    public async Task AddBlockFromTemplateAfterAsync(Guid blockTemplateId, string? anchorItemType, Guid? anchorItemId, CancellationToken cancellationToken = default)
    {
        var block = await _dynamicRecordViewModel.AddBlockFromTemplateAsync(blockTemplateId, cancellationToken);
        await PlaceBlockOnSelectedPageAsync(block, cancellationToken);
        await MoveNewBlockAfterItemAsync(block, anchorItemType, anchorItemId, cancellationToken);
        ObserveDynamicFields();
    }

    private async Task MoveNewPageItemAfterItemAsync(
        string newItemType,
        Guid newItemId,
        string? anchorItemType,
        Guid? anchorItemId,
        CancellationToken cancellationToken)
    {
        if (newItemId == Guid.Empty || anchorItemId is not Guid anchor || anchor == Guid.Empty ||
            string.IsNullOrWhiteSpace(anchorItemType))
            return;

        var page = Pages.FirstOrDefault(item => item.Id == SelectedPageId);
        var ordered = page?.Items.OrderBy(item => item.DisplayOrder).ToList() ?? [];
        var anchorIndex = ordered.FindIndex(item =>
            string.Equals(item.Type, anchorItemType, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(anchorItemType, "Block", StringComparison.OrdinalIgnoreCase)
                ? item.BlockId == anchor
                : item.FieldId == anchor));
        var next = anchorIndex >= 0 && anchorIndex + 1 < ordered.Count ? ordered[anchorIndex + 1] : null;
        if (next is null)
            return;

        var nextId = string.Equals(next.Type, "Block", StringComparison.OrdinalIgnoreCase)
            ? next.BlockId
            : next.FieldId;
        if (nextId is Guid targetId && targetId != Guid.Empty)
            await MovePageItemOnSelectedPageAsync(newItemType, newItemId, next.Type, targetId, cancellationToken: cancellationToken, recordHistory: false);
    }

    private async Task MoveNewBlockAfterItemAsync(DynamicRecordBlockItem block, string? anchorItemType, Guid? anchorItemId, CancellationToken cancellationToken)
    {
        if (anchorItemId is not Guid anchor || anchor == Guid.Empty || string.IsNullOrWhiteSpace(anchorItemType)) return;
        var page = Pages.FirstOrDefault(item => item.Id == SelectedPageId);
        var ordered = page?.Items.OrderBy(item => item.DisplayOrder).ToList() ?? [];
        var anchorIndex = ordered.FindIndex(item => string.Equals(item.Type, anchorItemType, StringComparison.OrdinalIgnoreCase) &&
            (anchorItemType == "Block" ? item.BlockId == anchor : item.FieldId == anchor));
        var next = anchorIndex >= 0 && anchorIndex + 1 < ordered.Count ? ordered[anchorIndex + 1] : null;
        if (next is null) return;
        var nextId = next.Type == "Block" ? next.BlockId : next.FieldId;
        if (nextId is Guid targetId && targetId != Guid.Empty)
            await MovePageItemOnSelectedPageAsync("Block", block.BlockDefinitionId, next.Type, targetId, cancellationToken: cancellationToken, recordHistory: false);
    }
    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.GetBlockTemplatesAsync(cancellationToken);

    public async Task<DynamicRecordBlockItem> AddBlockFromTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default)
    {
        var block = await _dynamicRecordViewModel.AddBlockFromTemplateAsync(blockTemplateId, cancellationToken);
        await PlaceBlockOnSelectedPageAsync(block, cancellationToken);
        ObserveDynamicFields();
        return block;
    }

    public Task SaveBlockAsTemplateAsync(DynamicRecordBlockItem block, string name, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.SaveBlockAsTemplateAsync(block, name, cancellationToken);

    public Task UpdateFieldOptionsAsync(DynamicRecordFieldItem field, string optionsText, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.UpdateFieldOptionsAsync(field, optionsText, cancellationToken);

    public async Task AddFieldAsync(DynamicRecordBlockItem block, FieldType fieldType, string? label, CancellationToken cancellationToken = default)
    {
        await _dynamicRecordViewModel.AddFieldAsync(block, fieldType, label, cancellationToken);
        ObserveDynamicFields();
    }

    public async Task AddStandaloneFieldAsync(FieldType fieldType, string? label, CancellationToken cancellationToken = default)
    {
        await _dynamicRecordViewModel.AddStandaloneFieldAsync(fieldType, label, cancellationToken);
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        ObserveDynamicFields();
    }

    public async Task AddStandaloneFieldAfterAsync(
        FieldType fieldType,
        string? label,
        string? anchorItemType,
        Guid? anchorItemId,
        CancellationToken cancellationToken = default)
    {
        var existingIds = _dynamicRecordViewModel.StandaloneFields.Select(field => field.Id).ToHashSet();
        await _dynamicRecordViewModel.AddStandaloneFieldAsync(fieldType, label, cancellationToken);
        var field = _dynamicRecordViewModel.StandaloneFields.LastOrDefault(item => !existingIds.Contains(item.Id));
        if (field is not null)
            await MoveNewPageItemAfterItemAsync("Field", field.Id, anchorItemType, anchorItemId, cancellationToken);

        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        ObserveDynamicFields();
    }

    public async Task DeleteStandaloneFieldAsync(DynamicRecordFieldItem field, CancellationToken cancellationToken = default)
    {
        await _dynamicRecordViewModel.DeleteStandaloneFieldAsync(field, cancellationToken);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public async Task DeleteBlockAsync(DynamicRecordBlockItem block, CancellationToken cancellationToken = default)
    {
        await _dynamicRecordViewModel.DeleteBlockAsync(block, cancellationToken);
        var pages = Pages.Select(page => page with
        {
            Items = page.Items.Where(item => item.BlockId != block.BlockDefinitionId).ToArray()
        }).ToList();
        _dynamicRecordViewModel.SetPages(pages, SelectedPageId, recordHistory: false);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public Task DeleteFieldAsync(DynamicRecordBlockItem block, DynamicRecordFieldItem field, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.DeleteFieldAsync(block, field, cancellationToken);

    public Task MoveFieldAsync(DynamicRecordBlockItem block, DynamicRecordFieldItem field, int offset, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.MoveFieldAsync(block, field, offset, cancellationToken);

    public Task MoveFieldToBlockAsync(DynamicRecordBlockItem sourceBlock, DynamicRecordBlockItem targetBlock, DynamicRecordFieldItem field, int targetIndex, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.MoveFieldToBlockAsync(sourceBlock, targetBlock, field, targetIndex, cancellationToken);

    public Task MoveBlockAsync(DynamicRecordBlockItem block, int offset, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.MoveBlockAsync(block, offset, cancellationToken);

    public DynamicRecordBlockItem? FindBlock(DynamicRecordFieldItem field) =>
        EditableDynamicBlocks.FirstOrDefault(block => block.Fields.Contains(field));

    public Task CallDynamicFieldAsync(DynamicRecordFieldItem field)
    {
        if (!field.IsPhone || string.IsNullOrWhiteSpace(field.PhoneNumber)) return Task.CompletedTask;
        var number = $"{field.CountryCode}{field.PhoneNumber}".Replace(" ", string.Empty);
        return Launcher.Default.OpenAsync($"tel:{number}");
    }

    public Task OpenExternalFieldAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.OpenExternalFieldAsync(field);

    public Task PickDynamicLocationAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.PickLocationAsync(field);

    public Task OpenDynamicMapAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.OpenInMapAsync(field);

    public Task<bool> SaveDynamicAsync(CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.SaveAsync(cancellationToken, persistAllValues: true);

    public async Task ToggleBlockLockAsync(DynamicRecordBlockItem block, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);

        if (block.IsUnlocked)
        {
            await FlushAutoSaveAsync(cancellationToken);
            foreach (var field in block.Fields)
                field.IsEditing = false;
            block.IsUnlocked = false;
            OnPropertyChanged(nameof(CanEditFieldValues));
            return;
        }

        block.IsUnlocked = true;
        foreach (var field in block.Fields)
            field.IsEditing = true;
        OnPropertyChanged(nameof(CanEditFieldValues));
        AutoSaveStatus = "Modifications en cours…";
        OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
    }

    public async Task FlushAutoSaveAsync(CancellationToken cancellationToken = default)
    {
        if (!_isExistingClient)
            return;

        _autoSaveCts?.Cancel();
        _coreAutoSaveCts?.Cancel();
        await SavePendingFieldValuesAsync(cancellationToken);

        if (_coreAutoSavePending)
        {
            if (string.IsNullOrWhiteSpace(Identity) ||
                !TryParseCoordinate(Latitude, out var latitude) ||
                !TryParseCoordinate(Longitude, out var longitude))
                throw new InvalidOperationException("Vérifiez l’identité et les coordonnées avant de quitter.");

            await _coreSaveGate.WaitAsync(cancellationToken);
            try
            {
                await _clientService.UpdateAsync(CreateClient(latitude, longitude));
                _coreAutoSavePending = false;
            }
            finally
            {
                _coreSaveGate.Release();
            }
        }

        AutoSaveStatus = "Enregistré automatiquement";
        OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
    }

    private void ObserveDynamicFields()
    {
        foreach (var field in _observedFields)
            field.PropertyChanged -= OnDynamicFieldPropertyChanged;
        _observedFields.Clear();

        var fields = EditableDynamicBlocks
            .SelectMany(block => block.Fields)
            .Concat(_dynamicRecordViewModel.StandaloneFields);

        foreach (var field in fields.Distinct())
        {
            _observedFields.Add(field);
            field.PropertyChanged += OnDynamicFieldPropertyChanged;
        }
    }

    private void OnDynamicFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_isExistingClient ||
            sender is not DynamicRecordFieldItem field ||
            !field.IsEditing ||
            e.PropertyName is null ||
            !AutoSaveProperties.Contains(e.PropertyName))
            return;

        ScheduleAutoSave();
    }

    private void ScheduleAutoSave()
    {
        _autoSaveCts?.Cancel();
        _autoSaveCts?.Dispose();
        var cts = new CancellationTokenSource();
        _autoSaveCts = cts;
        AutoSaveStatus = "Modifications en cours…";
        OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
        _ = SaveAfterPauseAsync(cts);
    }

    private async Task SavePendingFieldValuesAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            if (await _dynamicRecordViewModel.SaveAsync(cancellationToken))
                return;
            if (attempt < 2)
                await Task.Delay(200, cancellationToken);
        }

        throw new InvalidOperationException("La sauvegarde est occupée ou indisponible. Les modifications restent en mémoire.");
    }

    private async Task SaveAfterPauseAsync(CancellationTokenSource cts)
    {
        try
        {
            await Task.Delay(750, cts.Token);
            IsSaving = true;
            OnPropertyChanged(nameof(IsSaving));
            await SavePendingFieldValuesAsync(cts.Token);
            AutoSaveStatus = "Enregistré automatiquement";
        }
        catch (OperationCanceledException) { }
        catch
        {
            AutoSaveStatus = "Échec de sauvegarde — réessayez";
        }
        finally
        {
            IsSaving = false;
            OnPropertyChanged(nameof(IsSaving));
            OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
        }
    }

    public void SelectPage(Guid pageId)
    {
        _dynamicRecordViewModel.SelectPage(pageId);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public async Task AddPageAsync(string title, CancellationToken cancellationToken = default)
    {
        var pages = Pages.ToList();
        var page = new DynamicFormTemplatePage(Guid.NewGuid(),
            string.IsNullOrWhiteSpace(title) ? $"Page {pages.Count + 1}" : title.Trim(),
            pages.Count, []);
        pages.Add(page);
        await SavePageLayoutAsync(pages, page.Id, cancellationToken);
    }

    public async Task CopySelectedPageAsync(CancellationToken cancellationToken = default)
    {
        var originalPages = Pages.ToList();
        var sourcePage = originalPages.FirstOrDefault(page => page.Id == SelectedPageId)
            ?? throw new InvalidOperationException("La page à copier n’existe plus.");

        using var structureChange = _dynamicRecordViewModel.BeginStructureChange();
        var copiedItems = new List<DynamicFormTemplatePageItem>();

        foreach (var pageItem in sourcePage.Items.OrderBy(item => item.DisplayOrder))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.Equals(pageItem.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                pageItem.BlockId is Guid blockId)
            {
                var sourceBlock = EditableDynamicBlocks.FirstOrDefault(block => block.BlockDefinitionId == blockId);
                if (sourceBlock is null || sourceBlock.IsStandaloneGroup)
                    continue;

                var copiedBlock = await _dynamicRecordViewModel.AddBlockAsync($"{sourceBlock.Name} (copie)", cancellationToken);

                foreach (var sourceField in sourceBlock.Fields)
                {
                    await _dynamicRecordViewModel.AddFieldAsync(copiedBlock, sourceField.FieldType, sourceField.Label, cancellationToken);
                    var copiedField = copiedBlock.Fields.LastOrDefault();
                    if (copiedField is not null)
                        await CopyFieldContentAsync(sourceField, copiedField, cancellationToken);
                }

                copiedItems.Add(new DynamicFormTemplatePageItem("Block", copiedBlock.BlockDefinitionId, null, copiedItems.Count));
            }
            else if (string.Equals(pageItem.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                     pageItem.FieldId is Guid fieldId)
            {
                var sourceField = _dynamicRecordViewModel.StandaloneFields.FirstOrDefault(field => field.Id == fieldId);
                if (sourceField is null)
                    continue;

                var previousIds = _dynamicRecordViewModel.StandaloneFields.Select(field => field.Id).ToHashSet();
                await _dynamicRecordViewModel.AddStandaloneFieldAsync(sourceField.FieldType, sourceField.Label, cancellationToken);
                var copiedField = _dynamicRecordViewModel.StandaloneFields.LastOrDefault(field => !previousIds.Contains(field.Id));
                if (copiedField is not null)
                {
                    await CopyFieldContentAsync(sourceField, copiedField, cancellationToken);
                    copiedItems.Add(new DynamicFormTemplatePageItem("Field", null, copiedField.Id, copiedItems.Count));
                }
            }
        }

        // AddBlockAsync temporarily appends new definitions to the selected page.
        // Rebuild from the pre-copy layout so those items exist only on the duplicate.
        var pages = originalPages.Select(page => page with { DisplayOrder = page.DisplayOrder }).ToList();
        var copiedPage = new DynamicFormTemplatePage(
            Guid.NewGuid(),
            $"{sourcePage.Title} (copie)",
            pages.Count,
            copiedItems);
        pages.Add(copiedPage);
        _dynamicRecordViewModel.SetPages(pages, copiedPage.Id, recordHistory: false);
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        ObserveDynamicFields();
    }

    private async Task CopyFieldContentAsync(
        DynamicRecordFieldItem source,
        DynamicRecordFieldItem target,
        CancellationToken cancellationToken)
    {
        if (source.IsDropdown && !string.IsNullOrWhiteSpace(source.Definition.OptionsJson))
        {
            try
            {
                var options = System.Text.Json.JsonSerializer.Deserialize<List<string>>(source.Definition.OptionsJson) ?? [];
                if (options.Count >= 2)
                    await _dynamicRecordViewModel.UpdateFieldOptionsAsync(target, string.Join("; ", options), cancellationToken);
            }
            catch (System.Text.Json.JsonException) { }
        }

        if (source.FieldType != FieldType.Meetings)
            target.RestoreSerializedValue(source.SerializeValue());
    }

    public async Task RenamePageAsync(Guid pageId, string title, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("Le titre de la page est obligatoire.");
        var pages = Pages.Select(page => page.Id == pageId
            ? page with { Title = title.Trim() }
            : page).ToList();
        await SavePageLayoutAsync(pages, pageId, cancellationToken);
    }

    public async Task DeletePageAsync(Guid pageId, CancellationToken cancellationToken = default)
    {
        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        if (pages.Count <= 1)
            throw new InvalidOperationException("Un modèle doit conserver au moins une page.");
        var removed = pages.SingleOrDefault(page => page.Id == pageId)
            ?? throw new InvalidOperationException("La page sélectionnée n’existe plus.");
        pages.Remove(removed);
        var targetIndex = Math.Min(removed.DisplayOrder, pages.Count - 1);
        var target = pages[targetIndex];
        pages[targetIndex] = target with
        {
            Items = target.Items.Concat(removed.Items.Select((item, index) =>
                item with { DisplayOrder = target.Items.Count + index })).ToArray()
        };
        pages = pages.Select((page, index) => page with { DisplayOrder = index }).ToList();
        await SavePageLayoutAsync(pages, pages[targetIndex].Id, cancellationToken);
    }

    public async Task MovePageItemOnSelectedPageAsync(
        string sourceType,
        Guid sourceId,
        string targetType,
        Guid targetId,
        bool placeAfter = false,
        CancellationToken cancellationToken = default,
        bool recordHistory = true)
    {
        if (sourceId == Guid.Empty || targetId == Guid.Empty ||
            string.Equals(sourceType, targetType, StringComparison.OrdinalIgnoreCase) && sourceId == targetId)
            return;

        static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id) =>
            string.Equals(item.Type, type, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(type, "Block", StringComparison.OrdinalIgnoreCase)
                ? item.BlockId == id
                : string.Equals(type, "Field", StringComparison.OrdinalIgnoreCase) && item.FieldId == id);

        var pages = Pages.ToList();
        var pageIndex = pages.FindIndex(page =>
            page.Id == SelectedPageId &&
            page.Items.Any(item => Matches(item, sourceType, sourceId)) &&
            page.Items.Any(item => Matches(item, targetType, targetId)));
        if (pageIndex < 0)
            return;

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => Matches(item, sourceType, sourceId));
        var targetIndex = items.FindIndex(item => Matches(item, targetType, targetId));
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            return;

        var source = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        if (sourceIndex < targetIndex)
            targetIndex--;
        if (placeAfter)
            targetIndex++;

        targetIndex = Math.Clamp(targetIndex, 0, items.Count);
        items.Insert(targetIndex, source);

        pages[pageIndex] = page with
        {
            Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };

        await SavePageLayoutAsync(pages, SelectedPageId, cancellationToken, recordHistory);
    }

    public Task MoveBlockOnSelectedPageAsync(
        Guid sourceBlockId,
        Guid targetBlockId,
        bool placeAfter = false,
        CancellationToken cancellationToken = default) =>
        MovePageItemOnSelectedPageAsync("Block", sourceBlockId, "Block", targetBlockId, placeAfter, cancellationToken);

    public async Task MovePageItemToEndAsync(string itemType, Guid itemId, CancellationToken cancellationToken = default)
    {
        if (itemId == Guid.Empty) return;
        static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id) =>
            string.Equals(item.Type, type, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(type, "Block", StringComparison.OrdinalIgnoreCase) ? item.BlockId == id : item.FieldId == id);
        var pages = Pages.ToList();
        var pageIndex = pages.FindIndex(page => page.Items.Any(item => Matches(item, itemType, itemId)));
        if (pageIndex < 0) return;
        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => Matches(item, itemType, itemId));
        if (sourceIndex < 0 || sourceIndex == items.Count - 1) return;
        var moving = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        items.Add(moving);
        pages[pageIndex] = page with { Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray() };
        await SavePageLayoutAsync(pages, page.Id, cancellationToken);
    }
    public async Task MovePageItemToPageAsync(
        string itemType,
        Guid itemId,
        Guid targetPageId,
        CancellationToken cancellationToken = default)
    {
        if (itemId == Guid.Empty || targetPageId == Guid.Empty ||
            (!string.Equals(itemType, "Block", StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(itemType, "Field", StringComparison.OrdinalIgnoreCase)))
            return;

        static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id) =>
            string.Equals(item.Type, type, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(type, "Block", StringComparison.OrdinalIgnoreCase)
                ? item.BlockId == id
                : item.FieldId == id);

        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourcePageIndex = pages.FindIndex(page => page.Items.Any(item => Matches(item, itemType, itemId)));
        var targetPageIndex = pages.FindIndex(page => page.Id == targetPageId);
        if (sourcePageIndex < 0 || targetPageIndex < 0 || sourcePageIndex == targetPageIndex)
            return;

        var sourcePage = pages[sourcePageIndex];
        var targetPage = pages[targetPageIndex];
        if (targetPage.Items.Any(item => Matches(item, itemType, itemId)))
            return;

        var sourceItems = sourcePage.Items.OrderBy(item => item.DisplayOrder).ToList();
        var itemIndex = sourceItems.FindIndex(item => Matches(item, itemType, itemId));
        if (itemIndex < 0)
            return;

        var movingItem = sourceItems[itemIndex];
        sourceItems.RemoveAt(itemIndex);
        var targetItems = targetPage.Items.OrderBy(item => item.DisplayOrder).ToList();
        targetItems.Add(movingItem with { DisplayOrder = targetItems.Count });

        pages[sourcePageIndex] = sourcePage with
        {
            Items = sourceItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        pages[targetPageIndex] = targetPage with
        {
            Items = targetItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        pages = pages.Select((page, index) => page with { DisplayOrder = index }).ToList();

        await SavePageLayoutAsync(pages, targetPageId, cancellationToken);
    }


    public async Task MoveStandaloneFieldAsync(
        DynamicRecordFieldItem field,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var pages = Pages.ToList();
        var pageIndex = pages.FindIndex(page => page.Items.Any(item => item.FieldId == field.Id));
        if (pageIndex < 0) return;
        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var index = items.FindIndex(item => item.FieldId == field.Id);
        var target = Math.Clamp(index + offset, 0, items.Count - 1);
        if (index < 0 || target == index) return;
        var item = items[index];
        items.RemoveAt(index);
        items.Insert(target, item);
        pages[pageIndex] = page with
        {
            Items = items.Select((entry, order) => entry with { DisplayOrder = order }).ToArray()
        };
        await SavePageLayoutAsync(pages, SelectedPageId, cancellationToken);
    }

    public async Task MovePageToTargetAsync(
        Guid sourcePageId,
        Guid targetPageId,
        CancellationToken cancellationToken = default)
    {
        if (sourcePageId == Guid.Empty || targetPageId == Guid.Empty || sourcePageId == targetPageId)
            return;

        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = pages.FindIndex(page => page.Id == sourcePageId);
        var targetIndex = pages.FindIndex(page => page.Id == targetPageId);
        if (sourceIndex < 0 || targetIndex < 0)
            return;

        var source = pages[sourceIndex];
        pages.RemoveAt(sourceIndex);
        pages.Insert(targetIndex, source);
        pages = pages.Select((page, index) => page with { DisplayOrder = index }).ToList();

        await SavePageLayoutAsync(pages, sourcePageId, cancellationToken);
    }

    public async Task MovePageAsync(Guid pageId, int offset, CancellationToken cancellationToken = default)
    {
        var pages = Pages.OrderBy(page => page.DisplayOrder).ToList();
        var index = pages.FindIndex(page => page.Id == pageId);
        if (index < 0) return;
        var target = Math.Clamp(index + offset, 0, pages.Count - 1);
        if (target == index) return;
        var page = pages[index];
        pages.RemoveAt(index);
        pages.Insert(target, page);
        pages = pages.Select((item, order) => item with { DisplayOrder = order }).ToList();
        await SavePageLayoutAsync(pages, pageId, cancellationToken);
    }

    private async Task PlaceBlockOnSelectedPageAsync(
        DynamicRecordBlockItem block,
        CancellationToken cancellationToken)
    {
        var pages = Pages.Select(page => page with
        {
            Items = page.Items.Where(item => item.BlockId != block.BlockDefinitionId).ToArray()
        }).ToList();
        var index = pages.FindIndex(page => page.Id == SelectedPageId);
        if (index < 0) index = 0;
        var page = pages[index];
        pages[index] = page with
        {
            Items = page.Items.Append(new DynamicFormTemplatePageItem(
                "Block", block.BlockDefinitionId, null, page.Items.Count)).ToArray()
        };
        await SavePageLayoutAsync(pages, page.Id, cancellationToken, recordHistory: false);
    }

    private async Task SavePageLayoutAsync(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid selectedPageId,
        CancellationToken cancellationToken,
        bool recordHistory = true)
    {
        if (!_dynamicRecordViewModel.IsDraft)
        {
            await _dynamicFormService.UpdatePageLayoutAsync(_workingTemplateId, pages, cancellationToken);
            await _dynamicRecordViewModel.SaveBackupAfterChangeAsync(cancellationToken);
        }
        _dynamicRecordViewModel.SetPages(pages, selectedPageId, recordHistory);
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public Task SaveStructureAsync(CancellationToken cancellationToken = default) =>
        IsStructureEditing ? _dynamicRecordViewModel.SaveTemplateChangesAsync(cancellationToken) : Task.CompletedTask;

    public Task<TemplateDefinition> SaveCurrentStructureAsTemplateAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        if (!_isExistingClient || _workingTemplateId == Guid.Empty)
        {
            throw new InvalidOperationException("Enregistrez d’abord le contact pour sauvegarder sa structure comme modèle.");
        }

        return _dynamicFormService.SaveClientTemplateAsync(_workingTemplateId, name, cancellationToken);
    }

    public bool ValidateForSave()
    {
        Identity = Identity.Trim();
        TagsText = string.Join(", ", ParseTags(TagsText));
        ValidateAllProperties();
        OnPropertyChanged(nameof(IdentityError));
        ValidationError = _dynamicRecordViewModel.ValidateFieldValues();
        return !HasErrors &&
               string.IsNullOrWhiteSpace(ValidationError) &&
               TryParseCoordinate(Latitude, out _) &&
               TryParseCoordinate(Longitude, out _);
    }

    [RelayCommand]
    private async Task PickLocationAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var latitude = TryParseCoordinate(Latitude, out var currentLatitude) ? currentLatitude : null;
        var longitude = TryParseCoordinate(Longitude, out var currentLongitude) ? currentLongitude : null;
        var initialLocation = latitude.HasValue && longitude.HasValue
            ? new LocationResult(latitude.Value, longitude.Value, Address)
            : null;
        var location = await _mapProvider.PickAsync(initialLocation);
        if (location is null)
        {
            return;
        }

        await MainThread.InvokeOnMainThreadAsync(() => ApplyLocation(location));
    }

    public void ApplyLocation(LocationResult location)
    {
        Latitude = location.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Longitude = location.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Address = NormalizeAddress(location.Address);
    }

    private static string NormalizeAddress(string? address)
    {
        return string.IsNullOrWhiteSpace(address)
            ? string.Empty
            : string.Join(", ", address.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    [RelayCommand]
    public async Task<bool> SaveAsync()
    {
        if (!ValidateForSave() || IsBusy ||
            !TryParseCoordinate(Latitude, out var latitudeValue) ||
            !TryParseCoordinate(Longitude, out var longitudeValue))
        {
            return false;
        }

        if (!IsEditing)
        {
            return await SaveNewClientAsync();
        }

        try
        {
            IsBusy = true;
            var client = CreateClient(latitudeValue, longitudeValue);
            await _clientService.UpdateAsync(client);
            OnPropertyChanged(nameof(ClientId));
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Client CreateClient(double? latitude, double? longitude) => new()
    {
        Id = _clientId,
        Identity = Identity.Trim(),
        FirstName = Identity.Trim(),
        LastName = string.Empty,
        TagsJson = System.Text.Json.JsonSerializer.Serialize(ParseTags(TagsText)),
        PhoneNumber = PhoneNumber.Trim(),
        Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
        Address = Address.Trim(),
        PostalCode = PostalCode.Trim(),
        City = City.Trim(),
        Country = Country.Trim(),
        Latitude = latitude,
        Longitude = longitude,
        Comment = Comment.Trim(),
        CreatedAt = _createdAt,
        UpdatedAt = DateTime.UtcNow
    };

    private static List<string> ParseTags(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return [];
        try
        {
            if (value.TrimStart().StartsWith("[", StringComparison.Ordinal))
            {
                return (System.Text.Json.JsonSerializer.Deserialize<List<string>>(value) ?? [])
                    .Where(tag => !string.IsNullOrWhiteSpace(tag))
                    .Select(tag => tag.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
        }
        catch (System.Text.Json.JsonException)
        {
        }

        return value.Split([',', ';', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static bool TryParseCoordinate(string? value, out double? coordinate)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            coordinate = null;
            return true;
        }

        if (double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            coordinate = parsed;
            return true;
        }

        coordinate = null;
        return false;
    }
}

public sealed record FieldPaletteItem(string Label, FieldType Type)
{
    public string Icon => Type switch
    {
        FieldType.ShortText => "Aa",
        FieldType.LongText => "≡",
        FieldType.Number => "123",
        FieldType.Date => "▦",
        FieldType.Phone => "☎",
        FieldType.Address => "⌖",
        FieldType.GeoPoint => "◎",
        FieldType.Email => "@",
        FieldType.Url => "↗",
        FieldType.Checkbox => "☑",
        FieldType.Dropdown => "☷",
        FieldType.Comment => "❝",
        FieldType.Document => "▤",
        FieldType.Meetings => "◷",
        _ => "＋"
    };
}
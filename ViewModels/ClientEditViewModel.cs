using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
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
    private bool _isExternalRecord;
    private Guid _requiredExternalBlockId;
    private Guid _workingTemplateId;
    private Guid _sourceTemplateId;
    private bool _templateSelectionLoaded;
    private bool _structureEditing;
    private bool _historyEventsSubscribed;
    private readonly RecordEditingSession _editingSession = new();

    private void EnsureEditingSession()
    {
        if (_editingSession.IsActive) return;
        // Snapshot the complete record, not only the currently selected page.
        // Standalone fields are stored separately and must not be duplicated via DisplayBlocks.
        var fields = _dynamicRecordViewModel.Blocks.SelectMany(block => block.Fields)
            .Concat(_dynamicRecordViewModel.StandaloneFields)
            .ToArray();
        // Keep identity validation strict: duplicate IDs must fail visibly rather
        // than silently selecting the first field and corrupting rollback.
        var values = fields.Select(field =>
            new KeyValuePair<Guid, string>(field.Id, field.SerializeValue()));
        _editingSession.Begin(values);
    }

    private void EnsureStructureHistorySubscription()
    {
        if (_historyEventsSubscribed) return;
        _dynamicRecordViewModel.StructureHistoryChanged += OnStructureHistoryChanged;
        _historyEventsSubscribed = true;
    }

    private void OnStructureHistoryChanged(object? sender, EventArgs e)
    {
        _hasUnsavedStructureChanges = true;
        OnPropertyChanged(nameof(HasPendingEdits));
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }
    private bool _isLoadingClient;
    private bool _hasUnsavedStructureChanges;
    private bool _hasPendingChanges;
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
    public bool HasPendingChanges
    {
        get => _hasPendingChanges;
        private set
        {
            if (SetProperty(ref _hasPendingChanges, value))
                OnPropertyChanged(nameof(HasPendingChanges));
        }
    }
    public bool HasPendingEdits => IsNewClient || HasPendingChanges || _hasUnsavedStructureChanges;
    public bool HasAutoSaveError => AutoSaveStatus.StartsWith("Échec", StringComparison.Ordinal);
    public bool IsSaving { get; private set; }

    // Expose le regroupement d'opérations structurelles au code-behind de la page.
    public IDisposable BeginStructureChange() => _dynamicRecordViewModel.BeginStructureChange();

    public bool IsEditing => _isExistingClient || _isExternalRecord;

    public bool IsNewClient => !_isExistingClient && !_isExternalRecord;

    public bool IsExternalRecord => _isExternalRecord;

    public string PagesSectionTitle => _isExternalRecord ? "Pages du rendez-vous" : "Pages de la fiche";
    public string ContentSectionTitle => _isExternalRecord ? "Structure du rendez-vous" : "Contenu de la fiche";
    public string StructureModeDescription => _isExternalRecord
        ? "MODE STRUCTURE DU RENDEZ-VOUS · Modifiez l’organisation des pages, blocs et champs du modèle utilisé par les rendez-vous."
        : "MODE STRUCTURE · Déverrouillez un bloc pour ajouter ses champs. Maintenez les poignées pour déplacer les éléments ; glissez un onglet pour réordonner les pages.";

    public bool IsContactContext => !_isExternalRecord;

    public bool IsStructureEditing => IsNewClient || _structureEditing;

    // New contacts must be buildable and fillable in one pass. Existing contacts keep
    // structure editing separate from value editing.
    public bool CanEditFieldValues =>
        !_isExistingClient || !_structureEditing || EditableDynamicBlocks.Any(block => block.IsUnlocked);

    public bool IsExistingStructureEditing => (_isExistingClient || _isExternalRecord) && _structureEditing;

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
        if ((!_isExistingClient && !_isExternalRecord) || !_structureEditing)
            return;

        await _dynamicRecordViewModel.CancelStructureDraftAsync(cancellationToken);
        _structureEditing = false;
        _hasUnsavedStructureChanges = false;
        HasPendingChanges = false;
        OnPropertyChanged(nameof(HasPendingEdits));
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
            {
                block.IsStructureEditing = IsStructureEditing;
                block.IsSystemRequired = _isExternalRecord &&
                    _requiredExternalBlockId != Guid.Empty &&
                    block.BlockDefinitionId == _requiredExternalBlockId;
                foreach (var fieldItem in block.Fields)
                {
                    fieldItem.IsStructureProtected = block.IsSystemRequired;
                    fieldItem.CanEditStructure = block.IsStructureEditing && !block.IsSystemRequired;
                    if (_isExternalRecord && block.IsSystemRequired)
                        fieldItem.AllowProtectedStructureOptions();
                }
            }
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
        new("Commentaire", FieldType.Comment), new("Document", FieldType.Document)
    ];

    public IReadOnlyList<DynamicRecordBlockItem> EditableBlocksOnSelectedPage
    {
        get
        {
            var page = Pages.FirstOrDefault(item => item.Id == SelectedPageId);
            if (page is null)
                return [];

            var blockIds = page.Items
                .Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase))
                .Select(item => item.BlockId)
                .ToHashSet();
            var standaloneFieldIds = page.Items
                .Where(item => string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase))
                .Select(item => item.FieldId)
                .ToHashSet();

            return EditableDynamicBlocks.Where(block =>
                block.IsStandaloneGroup
                    ? block.Fields.Any(candidateField => standaloneFieldIds.Contains(candidateField.Id))
                    : blockIds.Contains(block.BlockDefinitionId)).ToArray();
        }
    }
    public IReadOnlyList<DynamicFormTemplatePage> Pages => _dynamicRecordViewModel.Pages;

    public Action<string>? DiagnosticSink { get; set; }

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

    public IReadOnlyList<string> TagPreviewItems => ClientTagInputOperations.ParseTags(TagsText);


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
        _isExternalRecord = false;
        _isExistingClient = client is not null;
        _structureEditing = structureEditing;
        _clientId = client?.Id ?? Guid.NewGuid();
        _createdAt = client?.CreatedAt ?? DateTime.UtcNow;
        _workingTemplateId = Guid.Empty;
        _sourceTemplateId = Guid.Empty;
        _templateSelectionLoaded = false;

        Identity = client?.FullName ?? string.Empty;
        TagsText = string.Join(", ", ClientTagInputOperations.ParseTags(client?.TagsJson));
        PhoneNumber = client?.PhoneNumber ?? string.Empty;
        Email = client?.Email;
        Address = client?.Address ?? string.Empty;
        PostalCode = client?.PostalCode ?? string.Empty;
        City = client?.City ?? string.Empty;
        Country = client?.Country ?? string.Empty;
        Latitude = client?.Latitude?.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Longitude = client?.Longitude?.ToString(System.Globalization.CultureInfo.InvariantCulture);
		Comment = client?.Comment ?? string.Empty;
		_savedCoreValues = CaptureCoreValues();
		_newDraftValuesTouched = false;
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

    partial void OnIdentityChanged(string value) => MarkPendingChanges();
    partial void OnTagsTextChanged(string value)
    {
        OnPropertyChanged(nameof(TagPreviewItems));
        MarkPendingChanges();
    }
    partial void OnPhoneNumberChanged(string value) => MarkPendingChanges();
    partial void OnEmailChanged(string? value) => MarkPendingChanges();
    partial void OnAddressChanged(string value) => MarkPendingChanges();
    partial void OnPostalCodeChanged(string value) => MarkPendingChanges();
    partial void OnCityChanged(string value) => MarkPendingChanges();
    partial void OnCountryChanged(string value) => MarkPendingChanges();
    partial void OnLatitudeChanged(string? value) => MarkPendingChanges();
    partial void OnLongitudeChanged(string? value) => MarkPendingChanges();
    partial void OnCommentChanged(string value) => MarkPendingChanges();

    private IEnumerable<KeyValuePair<Guid, string>> CaptureDynamicFieldValues() =>
        _dynamicRecordViewModel.Blocks.SelectMany(block => block.Fields)
            .Concat(_dynamicRecordViewModel.StandaloneFields)
            .Select(field => new KeyValuePair<Guid, string>(field.Id, field.SerializeValue()));

    private void RefreshEditingSession()
    {
        if (!_editingSession.IsActive)
            return;
        HasPendingChanges = _editingSession.RefreshDirty(CaptureDynamicFieldValues());
        OnPropertyChanged(nameof(HasPendingEdits));
    }

    private void MarkPendingChanges()
    {
        if ((!_isExistingClient && !_isExternalRecord) || _isLoadingClient)
            return;

        RefreshEditingSession();
        AutoSaveStatus = HasPendingChanges ? "Modifications en attente" : string.Empty;
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
        OnPropertyChanged(nameof(HasPendingEdits));
    }

    /// <summary>
    /// Loads a non-contact dynamic record in the exact same structure editor used by contact sheets.
    /// Appointment records use this path so drag/drop, insertion zones, locks and undo/redo stay shared.
    /// </summary>
    public async Task LoadExternalRecordAsync(
        EntityRecordModel record,
        TemplateDefinition template,
        Guid requiredBlockId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(template);
        if (record.Record.TemplateId != template.Template.Id)
            throw new InvalidOperationException("Le modèle fourni ne correspond pas à la fiche.");

        _isLoadingClient = true;
        _isExistingClient = false;
        _isExternalRecord = true;
        _structureEditing = true;
        _clientId = Guid.Empty;
        _workingTemplateId = template.Template.Id;
        _sourceTemplateId = template.Template.Id;
        _requiredExternalBlockId = requiredBlockId;
        _templateSelectionLoaded = true;
        Identity = string.Empty;
        TagsText = string.Empty;
        PhoneNumber = string.Empty;
        Email = string.Empty;
        Address = string.Empty;
        PostalCode = string.Empty;
        City = string.Empty;
        Country = string.Empty;
        Latitude = string.Empty;
        Longitude = string.Empty;
        Comment = string.Empty;

        EnsureStructureHistorySubscription();
        _dynamicRecordViewModel.DiagnosticSink = DiagnosticSink;
        await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
        foreach (var block in _dynamicRecordViewModel.Blocks)
            if (!block.IsStandaloneGroup)
                block.AllowRequiredBlockOptions();
        // LoadStructureDraftAsync resets its undo history and raises the shared
        // history notification. That notification is not a user mutation: do not
        // mark the external template dirty or attempt a workspace-scoped write
        // merely because the editor was opened.
        _hasUnsavedStructureChanges = false;
        SelectedTemplate = template.Template;
        ObserveDynamicFields();
        _isLoadingClient = false;

        OnPropertyChanged(nameof(IsEditing));
        OnPropertyChanged(nameof(IsNewClient));
        OnPropertyChanged(nameof(IsExternalRecord));
        OnPropertyChanged(nameof(IsContactContext));
        OnPropertyChanged(nameof(IsStructureEditing));
        OnPropertyChanged(nameof(IsExistingStructureEditing));
        OnPropertyChanged(nameof(CanEditFieldValues));
        OnPropertyChanged(nameof(IsIdentityEditable));
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(IsTemplateSelectionLoaded));
    }

    public async Task LoadTemplateSelectionAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        var loadTimer = Stopwatch.StartNew();
        var stageTimer = Stopwatch.StartNew();
        EnsureStructureHistorySubscription();
        // The full template catalog is only needed when the user can change structure.
        // Content-only editing loads the single assigned template below instead.
        var templates = _structureEditing || !_isExistingClient
            ? await _dynamicFormService.GetTemplatesAsync(cancellationToken)
            : Array.Empty<TemplateDefinition>();
        DiagnosticSink?.Invoke(
            $"ClientEdit.Load.TemplatesCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; Templates={templates.Count}; ExistingClient={_isExistingClient}; StructureEditing={_structureEditing}");
        stageTimer.Restart();
        Templates.Clear();
        if (!_isExistingClient)
            Templates.Add(EmptyTemplate);
        _templatePreviews.Clear();
        _templatePreviews[EmptyTemplate.Id] = "Coordonnées, carte, agenda, commentaires et documents prêts à compléter.";
        foreach (var template in templates.Where(item =>
                     string.Equals(item.Template.EntityType, "Client", StringComparison.OrdinalIgnoreCase)))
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
            DiagnosticSink?.Invoke(
                $"ClientEdit.Load.RecordLookupCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; RecordFound={existingRecord is not null}");
            stageTimer.Restart();
            if (existingRecord is null)
            {
                await _dynamicFormService.EnsureClientTemplateAsync(
                    clientId,
                    Guid.Empty,
                    cancellationToken);
                DiagnosticSink?.Invoke(
                    $"ClientEdit.Load.EnsureTemplateCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}");
                stageTimer.Restart();
                existingRecord = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken);
                DiagnosticSink?.Invoke(
                    $"ClientEdit.Load.RecordReloadCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; RecordFound={existingRecord is not null}");
                stageTimer.Restart();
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
            DiagnosticSink?.Invoke(
                $"ClientEdit.Load.TemplateDefinitionReady; ElapsedMs={stageTimer.ElapsedMilliseconds}; Blocks={selectedDefinition.Blocks.Count}; Fields={selectedDefinition.Blocks.Sum(block => block.Fields.Count) + selectedDefinition.StandaloneFields.Count}; Pages={selectedDefinition.Pages.Count}");
            stageTimer.Restart();
            _dynamicRecordViewModel.DiagnosticSink = DiagnosticSink;
            if (_structureEditing)
                await _dynamicRecordViewModel.LoadStructureDraftAsync(existingRecord, selectedDefinition, cancellationToken);
            else
                await _dynamicRecordViewModel.LoadAsync(existingRecord, selectedDefinition, cancellationToken);
            DiagnosticSink?.Invoke(
                $"ClientEdit.Load.DynamicRecordCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}");
            stageTimer.Restart();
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
        DiagnosticSink?.Invoke(
            $"ClientEdit.Load.FieldObservationCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; TotalElapsedMs={loadTimer.ElapsedMilliseconds}; DisplayBlocks={EditableDynamicBlocks.Count}");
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
            ? ClientEditTemplateOperations.CreateStarterTemplate()
            : await _dynamicFormService.GetTemplateAsync(template.Id, cancellationToken)
                ?? throw new InvalidOperationException("Le template sélectionné n’existe plus.");
        _sourceTemplateId = template.Id;
        _workingTemplateId = template.Id;
        await _dynamicRecordViewModel.LoadDraftAsync(source, cancellationToken);
        OnPropertyChanged(nameof(SelectedTemplateId));
    }



    public async Task<bool> SaveNewClientAsync(CancellationToken cancellationToken = default)
    {
        if (_isExistingClient || !ValidateForSave() || IsBusy ||
            !ClientLocationInputOperations.TryParseLatitude(Latitude, out var latitudeValue) ||
            !ClientLocationInputOperations.TryParseLongitude(Longitude, out var longitudeValue))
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

        EnsureEditingSession();
        if (block.IsUnlocked)
        {
            foreach (var field in block.Fields)
                field.IsEditing = false;
            _editingSession.SetGroupUnlocked(
                block.BlockDefinitionId,
                block.Fields.Select(field => field.Id),
                unlocked: false);
            block.IsUnlocked = false;
            OnPropertyChanged(nameof(CanEditFieldValues));
            return;
        }

        block.IsUnlocked = true;
        foreach (var field in block.Fields)
            field.IsEditing = true;
        _editingSession.SetGroupUnlocked(
            block.BlockDefinitionId,
            block.Fields.Select(field => field.Id),
            unlocked: true);
        OnPropertyChanged(nameof(CanEditFieldValues));
        AutoSaveStatus = "Modifications en cours…";
        OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
    }

    /// <summary>Restores dynamic values to the baseline captured when editing began.</summary>
    public void CancelValueEditing()
    {
        if (_editingSession.IsActive)
        {
            _editingSession.RestoreValues((id, value) =>
            {
                var field = _dynamicRecordViewModel.Blocks.SelectMany(block => block.Fields)
                    .Concat(_dynamicRecordViewModel.StandaloneFields)
                    .FirstOrDefault(candidate => candidate.Id == id);
                field?.RestoreSerializedValue(value);
            });

            foreach (var field in _dynamicRecordViewModel.Blocks.SelectMany(block => block.Fields)
                         .Concat(_dynamicRecordViewModel.StandaloneFields))
            {
                field.IsEditing = false;
                field.IsBlockEditing = false;
            }
        }

        if (_editingSession.IsActive)
            _editingSession.SetUnlocked(_editingSession.UnlockedElementIds.ToArray(), false);
        foreach (var block in _dynamicRecordViewModel.Blocks)
        {
            block.IsUnlocked = false;
            foreach (var field in block.Fields)
                field.IsBlockEditing = false;
        }

		RestoreCoreValues();
		_newDraftValuesTouched = false;
		HasPendingChanges = false;
        AutoSaveStatus = "Modifications annulées";
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasPendingEdits));
        OnPropertyChanged(nameof(CanEditFieldValues));
    }

    /// <summary>True when leaving the editor would lose something the user entered.</summary>
	public bool HasUnsavedChanges => HasPendingChanges || _hasUnsavedStructureChanges ||
		_newDraftValuesTouched || !CaptureCoreValues().SequenceEqual(_savedCoreValues);

	private bool _newDraftValuesTouched;
	private string[] _savedCoreValues = [];

	private string[] CaptureCoreValues() =>
	[
		Identity, TagsText, PhoneNumber, Email ?? string.Empty, Address, PostalCode,
		City, Country, Latitude ?? string.Empty, Longitude ?? string.Empty, Comment
	];

	private void RestoreCoreValues()
	{
		if (_savedCoreValues.Length == 0)
			return;

		var saved = _savedCoreValues;
		Identity = saved[0];
		TagsText = saved[1];
		PhoneNumber = saved[2];
		Email = saved[3];
		Address = saved[4];
		PostalCode = saved[5];
		City = saved[6];
		Country = saved[7];
		Latitude = saved[8];
		Longitude = saved[9];
		Comment = saved[10];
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
		if (IsNewClient && sender is DynamicRecordFieldItem && e.PropertyName is not null &&
			AutoSaveProperties.Contains(e.PropertyName))
			_newDraftValuesTouched = true;

		if ((!_isExistingClient && !_isExternalRecord) ||
            IsStructureEditing ||
            sender is not DynamicRecordFieldItem field ||
            !field.IsEditing ||
            e.PropertyName is null ||
            !AutoSaveProperties.Contains(e.PropertyName))
            return;

        MarkPendingChanges();
    }

    public void SelectPage(Guid pageId)
    {
        _dynamicRecordViewModel.SelectPage(pageId);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public async Task AddListObjectAfterAsync(
        string objectKey,
        string? anchorItemType,
        Guid? anchorItemId,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(objectKey, "agenda-widget", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(objectKey, "agenda", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Ce type de liste n’est pas pris en charge.", nameof(objectKey));

        var existingPage = Pages.FirstOrDefault(page =>
            page.Items.Any(item =>
                string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(item.ObjectKey, objectKey, StringComparison.OrdinalIgnoreCase)));
        if (existingPage is not null)
            throw new InvalidOperationException(existingPage.Id == SelectedPageId
                ? "Cette liste est déjà présente sur cette page."
                : "Cette liste est déjà présente sur une autre page.");

        var pages = Pages.ToList();
        var pageIndex = pages.FindIndex(page => page.Id == SelectedPageId);
        if (pageIndex < 0)
            throw new InvalidOperationException("La page sélectionnée n’existe plus.");

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var insertIndex = items.Count;
        if (!string.IsNullOrWhiteSpace(anchorItemType) && anchorItemId is Guid anchorId && anchorId != Guid.Empty)
        {
            var anchorIndex = items.FindIndex(item =>
                string.Equals(item.Type, anchorItemType, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(anchorItemType, "Block", StringComparison.OrdinalIgnoreCase)
                    ? item.BlockId == anchorId
                    : item.FieldId == anchorId));
            if (anchorIndex >= 0)
                insertIndex = anchorIndex + 1;
        }

        items.Insert(insertIndex, new DynamicFormTemplatePageItem(
            "List", null, null, insertIndex, null, objectKey));
        pages[pageIndex] = page with
        {
            Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        await SavePageLayoutAsync(pages, page.Id, cancellationToken);
        await _dynamicRecordViewModel.RefreshMeetingsAsync(cancellationToken);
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

        // Rebuild the layout from the pre-copy snapshot: creation APIs may append definitions
        // to the selected page, but those additions must belong only to the duplicate.
        var copiedPage = DynamicFormPageLayoutOperations.CreateDuplicatedPage(
            sourcePage, Guid.NewGuid(), copiedItems, originalPages.Count);
        var pages = originalPages.Append(copiedPage).ToList();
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
        if (source.IsDropdown &&
            DynamicFieldOptionsCopyOperations.TryCreateCopyText(source.Definition.OptionsJson, out var optionsText))
        {
            await _dynamicRecordViewModel.UpdateFieldOptionsAsync(target, optionsText, cancellationToken);
        }

        if (source.FieldType is not (FieldType.Meetings or FieldType.AgendaHistory))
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
        bool recordHistory = true,
        string? sourceObjectKey = null,
        string? targetObjectKey = null)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MoveItemWithinPage(
            Pages, SelectedPageId, sourceType, sourceId, targetType, targetId,
            placeAfter, sourceObjectKey, targetObjectKey);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, SelectedPageId, cancellationToken, recordHistory);
    }

    public Task MoveBlockOnSelectedPageAsync(
        Guid sourceBlockId,
        Guid targetBlockId,
        bool placeAfter = false,
        CancellationToken cancellationToken = default) =>
        MovePageItemOnSelectedPageAsync("Block", sourceBlockId, "Block", targetBlockId, placeAfter, cancellationToken);

    public async Task RemoveListObjectFromPageAsync(
        string objectKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(objectKey))
            return;

        var updatedPages = Pages.Select(page => page with
        {
            Items = page.Items.Where(item =>
                !string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(item.ObjectKey, objectKey, StringComparison.OrdinalIgnoreCase)).ToArray()
        }).ToList();
        if (updatedPages.SelectMany(page => page.Items).Count() ==
            Pages.SelectMany(page => page.Items).Count())
            return;

        await SavePageLayoutAsync(updatedPages, SelectedPageId, cancellationToken);
    }

    public async Task MovePageItemToEndAsync(
        string itemType,
        Guid itemId,
        CancellationToken cancellationToken = default,
        string? objectKey = null)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MoveItemToEnd(Pages, itemType, itemId, objectKey);
        if (updatedPages is null) return;

        var affectedPageId = updatedPages
            .First(page => page.Items.Any(item =>
                string.Equals(item.Type, itemType, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(itemType, "List", StringComparison.OrdinalIgnoreCase)
                    ? string.Equals(item.ObjectKey, objectKey, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(itemType, "Block", StringComparison.OrdinalIgnoreCase)
                        ? item.BlockId == itemId
                        : item.FieldId == itemId))).Id;
        await SavePageLayoutAsync(updatedPages, affectedPageId, cancellationToken);
    }
    public async Task MovePageItemToPageAsync(
        string itemType,
        Guid itemId,
        Guid targetPageId,
        CancellationToken cancellationToken = default,
        string? objectKey = null)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MoveItemToPage(
            Pages, itemType, itemId, targetPageId, objectKey);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, targetPageId, cancellationToken);
    }

    public async Task MovePageItemToPageAtAsync(
        string itemType,
        Guid itemId,
        Guid targetPageId,
        string? anchorType = null,
        Guid anchorId = default,
        bool placeAfter = false,
        CancellationToken cancellationToken = default)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MoveItemToPageAt(
            Pages, itemType, itemId, targetPageId, anchorType, anchorId, placeAfter);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, targetPageId, cancellationToken);
    }

    public Task MoveFieldToIndexAsync(
        DynamicRecordBlockItem block,
        DynamicRecordFieldItem field,
        int targetIndex,
        CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.MoveFieldToIndexAsync(block, field, targetIndex, cancellationToken);

    public async Task MoveStandaloneFieldAsync(
        DynamicRecordFieldItem field,
        int offset,
        CancellationToken cancellationToken = default)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MoveStandaloneFieldByOffset(Pages, field.Id, offset);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, SelectedPageId, cancellationToken);
    }

    public async Task MovePageToTargetAsync(
        Guid sourcePageId,
        Guid targetPageId,
        CancellationToken cancellationToken = default)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MovePage(Pages, sourcePageId, targetPageId);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, sourcePageId, cancellationToken);
    }

    public async Task MovePageAsync(Guid pageId, int offset, CancellationToken cancellationToken = default)
    {
        var updatedPages = DynamicFormPageLayoutOperations.MovePageByOffset(Pages, pageId, offset);
        if (updatedPages is null) return;

        await SavePageLayoutAsync(updatedPages, pageId, cancellationToken);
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

    public async Task SaveStructureAsync(CancellationToken cancellationToken = default)
    {
        if (!IsStructureEditing || !_hasUnsavedStructureChanges)
            return;

        await _dynamicRecordViewModel.SaveTemplateChangesAsync(cancellationToken);
        _hasUnsavedStructureChanges = false;
        HasPendingChanges = false;
        OnPropertyChanged(nameof(HasPendingEdits));
        AutoSaveStatus = "Modification sauvegardée";
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
    }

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
        TagsText = string.Join(", ", ClientTagInputOperations.ParseTags(TagsText));
        ValidateAllProperties();
        OnPropertyChanged(nameof(IdentityError));
        ValidationError = _dynamicRecordViewModel.ValidateFieldValues();
        if (_isExternalRecord)
            return string.IsNullOrWhiteSpace(ValidationError);

        return !HasErrors &&
               string.IsNullOrWhiteSpace(ValidationError) &&
               ClientLocationInputOperations.TryParseLatitude(Latitude, out _) &&
               ClientLocationInputOperations.TryParseLongitude(Longitude, out _);
    }

    [RelayCommand]
    private async Task PickLocationAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var latitude = ClientLocationInputOperations.TryParseLatitude(Latitude, out var currentLatitude) ? currentLatitude : null;
        var longitude = ClientLocationInputOperations.TryParseLongitude(Longitude, out var currentLongitude) ? currentLongitude : null;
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
        Address = ClientLocationInputOperations.NormalizeAddress(location.Address);
    }

    [RelayCommand]
    public async Task<bool> SaveAsync()
    {
        if (_isExternalRecord)
        {
            var externalSaved = await SaveDynamicAsync();
            if (externalSaved)
            {
                _editingSession.Complete();
                HasPendingChanges = false;
                OnPropertyChanged(nameof(HasPendingEdits));
            }
            return externalSaved;
        }

        if (!ValidateForSave() || IsBusy ||
            !ClientLocationInputOperations.TryParseLatitude(Latitude, out var latitudeValue) ||
            !ClientLocationInputOperations.TryParseLongitude(Longitude, out var longitudeValue))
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
			_savedCoreValues = CaptureCoreValues();
            _editingSession.Complete();
            HasPendingChanges = false;
            _hasUnsavedStructureChanges = false;
            OnPropertyChanged(nameof(HasPendingEdits));
            AutoSaveStatus = "Modification sauvegardée";
            OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
            OnPropertyChanged(nameof(HasPendingEdits));
            OnPropertyChanged(nameof(ClientId));
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private Client CreateClient(double? latitude, double? longitude) =>
        ClientEditClientMapper.Map(
            _clientId,
            _createdAt,
            Identity,
            TagsText,
            PhoneNumber,
            Email,
            Address,
            PostalCode,
            City,
            Country,
            latitude,
            longitude,
            Comment,
            DateTime.UtcNow);


}

public sealed record FieldPaletteItem(string Label, FieldType Type)
{
    public string Icon => Type switch
    {
        FieldType.ShortText => "file_text.svg",
        FieldType.LongText => "message_square.svg",
        FieldType.Number => "settings.svg",
        FieldType.Date => "calendar_days.svg",
        FieldType.Phone => "phone_call.svg",
        FieldType.Address or FieldType.GeoPoint => "map_pin.svg",
        FieldType.Email => "mail.svg",
        FieldType.Url => "link.svg",
        FieldType.Checkbox => "edit.svg",
        FieldType.Dropdown => "layers.svg",
        FieldType.Comment => "message_circle.svg",
        FieldType.Document => "file_text.svg",
        FieldType.Meetings => "calendar_days.svg",
        FieldType.AgendaHistory => "history.svg",
        _ => "plus.svg"
    };
}
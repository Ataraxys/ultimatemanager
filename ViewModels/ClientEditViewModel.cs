using System.ComponentModel.DataAnnotations;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;
using UltimateManager.Application.DynamicForms;

namespace UltimateManager.ViewModels;

public partial class ClientEditViewModel(
    IClientService clientService,
    IMapProvider mapProvider,
    IDynamicFormQueries formQueries,
    IDynamicFormCommands formCommands,
    ClientDynamicRecordViewModel dynamicRecordViewModel) : ObservableValidator
{
    private readonly IClientService _clientService = clientService;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IDynamicFormQueries _formQueries = formQueries;
    private readonly IDynamicFormCommands _formCommands = formCommands;
    private readonly ClientDynamicRecordViewModel _dynamicRecordViewModel = dynamicRecordViewModel;
    private Guid _clientId;
    private DateTime _createdAt;
    private bool _isExistingClient;
    private Guid _workingTemplateId;
    private Guid _sourceTemplateId;
    private bool _templateSelectionLoaded;
    private bool _structureEditing;

    public bool IsEditing => _isExistingClient;

    public bool IsNewClient => !_isExistingClient;

    public bool IsStructureEditing => !_isExistingClient || _structureEditing;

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

    public ObservableCollection<DynamicRecordBlockItem> EditableDynamicBlocks => _dynamicRecordViewModel.Blocks;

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
        OnPropertyChanged(nameof(ClientId));
        OnPropertyChanged(nameof(IdentityError));
        OnPropertyChanged(nameof(IsTemplateSelectionLoaded));
    }

    public async Task LoadTemplateSelectionAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        var templates = await _formQueries.GetTemplatesAsync(cancellationToken);
        Templates.Clear();
        if (!_isExistingClient)
            Templates.Add(EmptyTemplate);
        _templatePreviews.Clear();
        _templatePreviews[EmptyTemplate.Id] = "Les coordonnées et l’identité sont gérées séparément des blocs.";
        foreach (var template in templates)
        {
            Templates.Add(MapTemplateHeader(template));
            _templatePreviews[template.Id] = string.Join(", ", template.Blocks.Select(block =>
                $"{block.Name} ({block.Fields.Count} champ{(block.Fields.Count > 1 ? "s" : string.Empty)})"));
        }

        DynamicRecordDto? existingRecord = null;
        if (_isExistingClient)
        {
            existingRecord = await _formQueries.GetRecordForExternalEntityAsync(clientId, cancellationToken);
            if (existingRecord is null)
            {
                var defaultTemplate = templates.FirstOrDefault(template => template.IsSystem)
                    ?? templates.FirstOrDefault(template => template.IsReusable);
                if (defaultTemplate is not null)
                {
                    await _formCommands.ApplyTemplateToClientsAsync(defaultTemplate.Id, [clientId], cancellationToken);
                    existingRecord = await _formQueries.GetRecordForExternalEntityAsync(clientId, cancellationToken);
                }
            }
        }

        if (_isExistingClient)
        {
            if (existingRecord is null || existingRecord.TemplateId == Guid.Empty)
                throw new InvalidOperationException("La fiche dynamique du client n’a pas pu être initialisée.");

            _workingTemplateId = existingRecord.TemplateId;
            await _dynamicRecordViewModel.LoadForClientAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.BeginEditing();
            SelectedTemplate = Templates.FirstOrDefault(template => template.Id == _workingTemplateId);
        }
        else
        {
            SelectedTemplate = EmptyTemplate;
            await PrepareWorkingTemplateAsync(SelectedTemplate, cancellationToken);
        }
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(SelectedTemplatePreview));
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

        if (!_structureEditing || template.Id == Guid.Empty || template.OwnerClientId is not null)
            return;

        // Persist the current contact values before replacing its private structure.
        if (!await _dynamicRecordViewModel.SaveAsync(cancellationToken, persistAllValues: true))
            throw new InvalidOperationException("Les valeurs actuelles de la fiche n’ont pas pu être sauvegardées.");

        await _formCommands.ApplyTemplateToClientsAsync(template.Id, [_clientId], cancellationToken);
        await _dynamicRecordViewModel.SaveBackupAfterChangeAsync(cancellationToken);
        var record = await _formQueries.GetRecordForExternalEntityAsync(_clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche du contact n’a pas pu être rechargée.");

        _workingTemplateId = record.TemplateId;
        _sourceTemplateId = template.Id;
        await _dynamicRecordViewModel.LoadForClientAsync(_clientId, cancellationToken);
        _dynamicRecordViewModel.BeginEditing();
        SelectedTemplate = template;
        OnPropertyChanged(nameof(SelectedTemplateId));
        OnPropertyChanged(nameof(SelectedTemplatePreview));
    }

    private async Task PrepareWorkingTemplateAsync(EntityTemplate template, CancellationToken cancellationToken)
    {
        var source = template.Id == Guid.Empty
            ? CreateStarterTemplate()
            : MapTemplateDefinition(await _formQueries.GetTemplateAsync(template.Id, cancellationToken)
                ?? throw new InvalidOperationException("Le template sélectionné n’existe plus."));
        _sourceTemplateId = template.Id;
        _workingTemplateId = template.Id;
        await _dynamicRecordViewModel.LoadDraftAsync(source, cancellationToken);
        OnPropertyChanged(nameof(SelectedTemplateId));
    }

    private static EntityTemplate MapTemplateHeader(DynamicTemplateDto template) => new()
    {
        Id = template.Id,
        WorkspaceId = template.WorkspaceId,
        Name = template.Name,
        EntityType = template.EntityType,
        OwnerClientId = template.OwnerClientId,
        IsSystem = template.IsSystem,
        IsReusable = template.IsReusable
    };

    private static TemplateDefinition MapTemplateDefinition(DynamicTemplateDto template) => new()
    {
        Template = MapTemplateHeader(template),
        Blocks = template.Blocks.Select(block => new BlockDefinitionModel
        {
            Block = new BlockDefinition
            {
                Id = block.Id,
                TemplateId = template.Id,
                Name = block.Name,
                DisplayOrder = block.DisplayOrder
            },
            Fields = block.Fields.Select(field => new FieldDefinition
            {
                Id = field.Id,
                LogicalId = field.LogicalId,
                BlockDefinitionId = block.Id,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToList()
        }).ToList()
    };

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
            var blocks = draft.Blocks.Select(block => new DynamicDraftBlockInput(
                block.Block.Name,
                block.Block.DisplayOrder,
                block.Fields.Select(field => new DynamicDraftFieldInput(
                    field.Id,
                    field.LogicalId,
                    field.Label,
                    field.FieldType,
                    field.DisplayOrder,
                    field.OptionsJson)).ToArray())).ToArray();
            var templateId = await _formCommands.CreateClientWithDraftAsync(
                client,
                blocks,
                _dynamicRecordViewModel.CaptureDraftValues(),
                cancellationToken);
            _isExistingClient = true;
            _workingTemplateId = templateId;
            await _dynamicRecordViewModel.LoadAsync(_clientId, templateId, cancellationToken);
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

    public Task AddBlockAsync(string? name, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.AddBlockAsync(name, cancellationToken);

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.GetBlockTemplatesAsync(cancellationToken);

    public Task<DynamicRecordBlockItem> AddBlockFromTemplateAsync(Guid blockTemplateId, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.AddBlockFromTemplateAsync(blockTemplateId, cancellationToken);

    public Task SaveBlockAsTemplateAsync(DynamicRecordBlockItem block, string name, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.SaveBlockAsTemplateAsync(block, name, cancellationToken);

    public Task UpdateFieldOptionsAsync(DynamicRecordFieldItem field, string optionsText, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.UpdateFieldOptionsAsync(field, optionsText, cancellationToken);


    public Task AddFieldAsync(DynamicRecordBlockItem block, FieldType fieldType, string? label, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.AddFieldAsync(block, fieldType, label, cancellationToken);

    public Task DeleteBlockAsync(DynamicRecordBlockItem block, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.DeleteBlockAsync(block, cancellationToken);

    public Task DeleteFieldAsync(DynamicRecordBlockItem block, DynamicRecordFieldItem field, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.DeleteFieldAsync(block, field, cancellationToken);

    public Task MoveFieldAsync(DynamicRecordBlockItem block, DynamicRecordFieldItem field, int offset, CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.MoveFieldAsync(block, field, offset, cancellationToken);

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

    public Task SaveStructureAsync(CancellationToken cancellationToken = default) =>
        IsStructureEditing ? _dynamicRecordViewModel.SaveTemplateChangesAsync(cancellationToken) : Task.CompletedTask;

    public async Task<TemplateDefinition> SaveCurrentStructureAsTemplateAsync(
        string name,
        CancellationToken cancellationToken = default)
    {
        if (!_isExistingClient || _workingTemplateId == Guid.Empty)
        {
            throw new InvalidOperationException("Enregistrez d’abord le contact pour sauvegarder sa structure comme modèle.");
        }

        var template = await _formCommands.CloneTemplateAsync(_workingTemplateId, name, requireClientOwnedSource: true, cancellationToken);
        return MapTemplateDefinition(template);
    }

    public bool ValidateForSave()
    {
        Identity = Identity.Trim();
        TagsText = string.Join(", ", ParseTags(TagsText));
        ValidateAllProperties();
        OnPropertyChanged(nameof(IdentityError));
        ValidationError = _dynamicRecordViewModel.ValidateRequiredFields();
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

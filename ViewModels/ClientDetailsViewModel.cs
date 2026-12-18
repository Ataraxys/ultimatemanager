using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientDetailsViewModel(
    IClientService clientService,
    IClientDynamicFormQueryService dynamicFormService,
    ClientDynamicRecordViewModel dynamicRecordViewModel,
    IMapProvider mapProvider,
    IClientDetailsPersistenceService detailsPersistenceService) : ObservableObject
{
    private readonly IClientService _clientService = clientService;
    private readonly IClientDynamicFormQueryService _dynamicFormService = dynamicFormService;
    private readonly ClientDynamicRecordViewModel _dynamicRecordViewModel = dynamicRecordViewModel;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IClientDetailsPersistenceService _detailsPersistenceService = detailsPersistenceService;
    private CancellationTokenSource? _autoSaveCts;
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

    public IReadOnlyList<DynamicRecordBlockItem> EditableDynamicBlocks => _dynamicRecordViewModel.DisplayBlocks;

    public IReadOnlyList<DynamicRecordFieldItem> EditableStandaloneFields => _dynamicRecordViewModel.StandaloneFields;

    public IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> Pages => _dynamicRecordViewModel.Pages;

    public Guid SelectedPageId => _dynamicRecordViewModel.SelectedPageId;

    public void SelectPage(Guid pageId)
    {
        _dynamicRecordViewModel.SelectPage(pageId);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public bool HasDynamicBlocks => _dynamicRecordViewModel.Blocks.Count > 0 || _dynamicRecordViewModel.StandaloneFields.Count > 0;

    public string TemplateName => _dynamicRecordViewModel.TemplateName;

    public Guid TemplateId => _dynamicRecordViewModel.TemplateId;

    [ObservableProperty]
    private Client? currentClient;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool isEditing;

    [ObservableProperty]
    private bool isSaving;

    [ObservableProperty]
    private string validationError = string.Empty;

    [ObservableProperty]
    private string identity = string.Empty;

    [ObservableProperty]
    private string tagsText = string.Empty;

    [ObservableProperty]
    private string phoneNumber = string.Empty;

    [ObservableProperty]
    private string email = string.Empty;

    [ObservableProperty]
    private string address = string.Empty;

    [ObservableProperty]
    private string postalCode = string.Empty;

    [ObservableProperty]
    private string city = string.Empty;

    [ObservableProperty]
    private string country = string.Empty;

    [ObservableProperty]
    private string comment = string.Empty;

    [ObservableProperty]
    private string latitude = string.Empty;

    [ObservableProperty]
    private string longitude = string.Empty;

    public bool HasLocation => CurrentClient?.Latitude is not null && CurrentClient.Longitude is not null;

    public bool HasPhone => !string.IsNullOrWhiteSpace(CurrentClient?.PhoneNumber);

    public bool HasAddress => !string.IsNullOrWhiteSpace(CurrentClient?.Address) ||
                              !string.IsNullOrWhiteSpace(CurrentClient?.PostalCode) ||
                              !string.IsNullOrWhiteSpace(CurrentClient?.City) ||
                              !string.IsNullOrWhiteSpace(CurrentClient?.Country);

    public bool HasComment => !string.IsNullOrWhiteSpace(CurrentClient?.Comment);

    public string FullAddress => string.Join(", ", new[]
    {
        CurrentClient?.Address,
        CurrentClient?.PostalCode,
        CurrentClient?.City,
        CurrentClient?.Country
    }.Where(value => !string.IsNullOrWhiteSpace(value)));

    public Task RefreshMeetingsAsync(CancellationToken cancellationToken = default) =>
        _dynamicRecordViewModel.RefreshMeetingsAsync(cancellationToken);

    public async Task LoadAsync(Guid id)
    {
        try
        {
            IsLoading = true;
            CurrentClient = await _clientService.GetByIdAsync(id);
            LoadEditableClientFields();
            await EnsureDynamicRecordLoadedAsync();
            ObserveDynamicFields();
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(HasDynamicBlocks));
            NotifyComputedProperties();
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task ToggleBlockLockAsync(DynamicRecordBlockItem block, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (block.IsUnlocked)
        {
            // Flush pending edits before closing the block.
            _autoSaveCts?.Cancel();
            await SavePendingFieldValuesAsync(cancellationToken);
            foreach (var field in block.Fields)
                field.IsEditing = false;
            block.IsUnlocked = false;
            AutoSaveStatus = "Enregistré";
        }
        else
        {
            block.IsUnlocked = true;
            foreach (var field in block.Fields)
                field.IsEditing = true;
            AutoSaveStatus = "Modifications en cours…";
        }
        OnPropertyChanged(nameof(AutoSaveStatus));
    }

    public async Task FlushAutoSaveAsync(CancellationToken cancellationToken = default)
    {
        _autoSaveCts?.Cancel();
        await SavePendingFieldValuesAsync(cancellationToken);
        AutoSaveStatus = "Enregistré";
        OnPropertyChanged(nameof(AutoSaveStatus));
    }

    private void ObserveDynamicFields()
    {
        foreach (var field in _observedFields)
            field.PropertyChanged -= OnDynamicFieldPropertyChanged;
        _observedFields.Clear();

        foreach (var field in EditableDynamicBlocks.SelectMany(block => block.Fields))
        {
            _observedFields.Add(field);
            field.PropertyChanged += OnDynamicFieldPropertyChanged;
        }
    }

    private void OnDynamicFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is not DynamicRecordFieldItem field ||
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
            await SavePendingFieldValuesAsync(cts.Token);
            AutoSaveStatus = "Enregistré automatiquement";
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            AutoSaveStatus = "Échec de sauvegarde — réessayez";
        }
        finally
        {
            IsSaving = false;
            OnPropertyChanged(nameof(IsSaving));
            OnPropertyChanged(nameof(AutoSaveStatus));
        }
    }

    public Task BeginEditingAsync()
    {
        if (CurrentClient is null || IsEditing)
        {
            return Task.CompletedTask;
        }

        _dynamicRecordViewModel.BeginEditing();
        IsEditing = true;
        return Task.CompletedTask;
    }

    public Task BeginFieldEditingAsync(DynamicRecordFieldItem field)
    {
        if (CurrentClient is null || IsEditing)
            return Task.CompletedTask;

        _dynamicRecordViewModel.BeginEditing(field);
        IsEditing = true;
        return Task.CompletedTask;
    }

    public Task BeginContentEditingAsync() => BeginEditingAsync();

    public async Task<Guid> GetTemplateIdAsync(CancellationToken cancellationToken = default)
    {
        if (TemplateId == Guid.Empty)
        {
            await EnsureDynamicRecordLoadedAsync(cancellationToken);
        }

        return TemplateId;
    }

    [RelayCommand]
    private Task BeginContentEditAsync() => BeginContentEditingAsync();

    public async Task<bool> SaveEditingAsync(CancellationToken cancellationToken = default)
    {
        var client = CurrentClient;
        if (client is null || !IsEditing || IsSaving)
        {
            return false;
        }

        var recordId = _dynamicRecordViewModel.RecordId;
        if (_dynamicRecordViewModel.IsDraft || recordId == Guid.Empty)
        {
            return false;
        }

        ValidationError = _dynamicRecordViewModel.ValidateFieldValues();
        if (!string.IsNullOrWhiteSpace(ValidationError))
            return false;

        try
        {
            IsSaving = true;
            ApplyEditableClientFields(client);
            var fieldValues = _dynamicRecordViewModel.CaptureFieldValues();
            await _detailsPersistenceService.SaveAsync(client, recordId, fieldValues, cancellationToken);

            _dynamicRecordViewModel.EndEditing();
            IsEditing = false;
            NotifyComputedProperties();
            return true;
        }
        finally
        {
            IsSaving = false;
        }
    }

    public async Task CancelEditingAsync()
    {
        if (CurrentClient is null)
        {
            return;
        }

        IsEditing = false;
        _dynamicRecordViewModel.EndEditing();
        await LoadAsync(CurrentClient.Id);
    }

    public Task CallDynamicFieldAsync(DynamicRecordFieldItem field)
    {
        if (!field.IsPhone || string.IsNullOrWhiteSpace(field.PhoneNumber))
        {
            return Task.CompletedTask;
        }

        var number = $"{field.CountryCode}{field.PhoneNumber}".Replace(" ", string.Empty);
        return Launcher.Default.OpenAsync($"tel:{number}");
    }

    public Task OpenExternalFieldAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.OpenExternalFieldAsync(field);

    public Task PickLocationAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.PickLocationAsync(field);

    public Task OpenInMapAsync(DynamicRecordFieldItem field) =>
        _dynamicRecordViewModel.OpenInMapAsync(field);

    public async Task PickClientLocationAsync(CancellationToken cancellationToken = default)
    {
        var latitude = 0d;
        var longitude = 0d;
        var hasCoordinates = double.TryParse(Latitude, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out latitude) &&
                             double.TryParse(Longitude, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out longitude);
        var initialLocation = hasCoordinates
            ? new LocationResult(latitude, longitude, Address)
            : null;
        var result = await _mapProvider.PickAsync(initialLocation, cancellationToken);
        if (result is null)
        {
            return;
        }

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            if (!string.IsNullOrWhiteSpace(result.Address))
            {
                Address = result.Address;
                PostalCode = string.Empty;
                City = string.Empty;
                Country = string.Empty;
            }

            Latitude = result.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Longitude = result.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (CurrentClient is not null)
            {
                CurrentClient.Address = Address;
                CurrentClient.PostalCode = PostalCode;
                CurrentClient.City = City;
                CurrentClient.Country = Country;
                CurrentClient.Latitude = result.Latitude;
                CurrentClient.Longitude = result.Longitude;
            }
        });
    }

    private void LoadEditableClientFields()
    {
        Identity = CurrentClient?.FullName ?? string.Empty;
        TagsText = string.Join(", ", ParseTags(CurrentClient?.TagsJson));
        PhoneNumber = CurrentClient?.PhoneNumber ?? string.Empty;
        Email = CurrentClient?.Email ?? string.Empty;
        Address = CurrentClient?.Address ?? string.Empty;
        PostalCode = CurrentClient?.PostalCode ?? string.Empty;
        City = CurrentClient?.City ?? string.Empty;
        Country = CurrentClient?.Country ?? string.Empty;
        Comment = CurrentClient?.Comment ?? string.Empty;
        Latitude = CurrentClient?.Latitude?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        Longitude = CurrentClient?.Longitude?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private void ApplyEditableClientFields(Client client)
    {
        var identity = Identity.Trim();
        var tags = ParseTags(TagsText);
        var phoneNumber = PhoneNumber.Trim();
        var email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
        var address = Address.Trim();
        var postalCode = PostalCode.Trim();
        var city = City.Trim();
        var country = Country.Trim();
        var comment = Comment.Trim();
        var latitude = double.TryParse(Latitude.Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedLatitude)
            ? (double?)parsedLatitude
            : null;
        var longitudeInput = Longitude.Trim();
        var longitude = double.TryParse(longitudeInput, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsedLongitude)
            ? (double?)parsedLongitude
            : null;

        client.Identity = identity;
        client.FirstName = identity;
        client.LastName = string.Empty;
        client.TagsJson = System.Text.Json.JsonSerializer.Serialize(tags);
        client.PhoneNumber = phoneNumber;
        client.Email = email;
        client.Address = address;
        client.PostalCode = postalCode;
        client.City = city;
        client.Country = country;
        client.Comment = comment;
        client.Latitude = latitude;
        client.Longitude = longitude;
    }

    [RelayCommand]
    private async Task CallAsync()
    {
        if (!HasPhone || CurrentClient is null)
        {
            return;
        }

        await Launcher.Default.OpenAsync($"tel:{CurrentClient.PhoneNumber}");
    }

    [RelayCommand]
    private async Task OpenMapAsync()
    {
        if (!HasLocation || CurrentClient is null)
        {
            return;
        }

        var latitude = CurrentClient.Latitude;
        var longitude = CurrentClient.Longitude;
        if (latitude is null || longitude is null)
        {
            return;
        }

        var latitudeText = latitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var longitudeText = longitude.Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var url = $"https://www.google.com/maps/search/?api=1&query={latitudeText},{longitudeText}";
        await Launcher.Default.OpenAsync(url);
    }

    [RelayCommand]
    private async Task CopyAddressAsync()
    {
        if (HasAddress)
        {
            await Clipboard.Default.SetTextAsync(FullAddress);
        }
    }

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

    private void NotifyComputedProperties()
    {
        OnPropertyChanged(nameof(HasLocation));
        OnPropertyChanged(nameof(HasPhone));
        OnPropertyChanged(nameof(HasAddress));
        OnPropertyChanged(nameof(HasComment));
        OnPropertyChanged(nameof(FullAddress));
    }

    private async Task EnsureDynamicRecordLoadedAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
        {
            return;
        }

        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(CurrentClient.Id, cancellationToken);
        if (record is null)
        {
            await _dynamicFormService.EnsureClientTemplateAsync(CurrentClient.Id, Guid.Empty, cancellationToken);
            record = await _dynamicFormService.GetRecordForExternalEntityAsync(CurrentClient.Id, cancellationToken);
        }

        if (record is null)
        {
            return;
        }

        await _dynamicRecordViewModel.LoadAsync(record, cancellationToken);
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(TemplateId));
    }
}

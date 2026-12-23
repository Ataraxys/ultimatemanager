using System.Collections.ObjectModel;
using System.Text.Json;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.Abstractions;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed record MeetingReminderOption(int Minutes, string Label);
public sealed record MeetingAddressOption(string Label, AddressValue Address, bool IsCustom = false);

public partial class MeetingEditorViewModel(
    IMeetingService meetingService,
    IClientService clientService,
    IAutomaticBackupService backupService,
    IMeetingReminderService reminderService,
    IDynamicFormQueryService dynamicFormQueryService,
    IMapProvider mapProvider) : ObservableObject
{
    private readonly IMeetingService _meetingService = meetingService;
    private readonly IClientService _clientService = clientService;
    private readonly IAutomaticBackupService _backupService = backupService;
    private readonly IMeetingReminderService _reminderService = reminderService;
    private readonly IDynamicFormQueryService _dynamicFormQueryService = dynamicFormQueryService;
    private readonly IMapProvider _mapProvider = mapProvider;
    private bool _isLoading;
    private CancellationTokenSource? _addressLoadCancellation;
    private Guid _meetingId;
    private DateTime _createdAt;

    public ObservableCollection<Client> Contacts { get; } = [];
    public ObservableCollection<MeetingAddressOption> AddressOptions { get; } = [];
    public bool HasContactAddresses => AddressOptions.Any(option => !option.IsCustom);
    [ObservableProperty] private MeetingAddressOption? selectedAddressOption;
    partial void OnSelectedAddressOptionChanged(MeetingAddressOption? value)
    {
        if (value is null)
            return;

        if (value.IsCustom)
        {
            MeetingAddress = null;
            Location = string.Empty;
            Latitude = string.Empty;
            Longitude = string.Empty;
            return;
        }

        // Reuse the selected AddressValue and expose its GPS point in the editor.
        MeetingAddress = value.Address;
        Location = value.Address.Address;
        Latitude = value.Address.Location?.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
        Longitude = value.Address.Location?.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
    }
    public IReadOnlyList<string> StatusOptions { get; } = ["Prévu", "Terminé", "Annulé"];
    public IReadOnlyList<MeetingReminderOption> ReminderOptions { get; } =
    [
        new(5, "5 minutes avant"),
        new(10, "10 minutes avant"),
        new(15, "15 minutes avant"),
        new(30, "30 minutes avant"),
        new(60, "1 heure avant"),
        new(1440, "24 heures avant")
    ];

    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private DateTime meetingDate = DateTime.Today;
    [ObservableProperty] private TimeSpan startTime = new(9, 0, 0);
    [ObservableProperty] private TimeSpan endTime = new(10, 0, 0);
    [ObservableProperty] private bool isAllDay;
    [ObservableProperty] private bool isReminderEnabled;
    [ObservableProperty] private MeetingReminderOption? selectedReminderOption;
    [ObservableProperty] private string location = string.Empty;
    [ObservableProperty] private AddressValue? meetingAddress;
    [ObservableProperty] private string latitude = string.Empty;
    [ObservableProperty] private string longitude = string.Empty;
    partial void OnLocationChanged(string value)
    {
        if (MeetingAddress is not null &&
            !string.Equals(MeetingAddress.Address, value, StringComparison.Ordinal))
        {
            // Update the selected value object in place; changing its label must not
            // discard the GPS point attached to that address.
            MeetingAddress.Address = value.Trim();
        }
    }
    [ObservableProperty] private string notes = string.Empty;
    [ObservableProperty] private Client? selectedContact;
    public bool HasSelectedContact => SelectedContact is not null;
    partial void OnSelectedReminderOptionChanged(MeetingReminderOption? value)
    {
        if (value is not null)
            ReminderMinutesBefore = value.Minutes;
    }
    public int ReminderMinutesBefore { get; private set; } = 15;
    partial void OnSelectedContactChanged(Client? value)
    {
        OnPropertyChanged(nameof(HasSelectedContact));
        if (!_isLoading)
            _ = LoadContactAddressesForSelectionAsync(value);
    }
    [ObservableProperty] private string statusLabel = "Prévu";

    public MeetingStatus Status
    {
        get => StatusLabel switch
        {
            "Terminé" => MeetingStatus.Completed,
            "Annulé" => MeetingStatus.Cancelled,
            _ => MeetingStatus.Planned
        };
        set => StatusLabel = value switch
        {
            MeetingStatus.Completed => "Terminé",
            MeetingStatus.Cancelled => "Annulé",
            _ => "Prévu"
        };
    }
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private bool isExistingMeeting;

    public async Task LoadAsync(Guid? meetingId = null, Guid? contactId = null, CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        _isLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            Contacts.Clear();
            foreach (var contact in (await _clientService.GetAllAsync(cancellationToken)).OrderBy(item => item.FullName))
                Contacts.Add(contact);

            Meeting meeting;
            if (meetingId is Guid id && id != Guid.Empty)
            {
                meeting = await _meetingService.GetByIdAsync(id, cancellationToken)
                    ?? throw new InvalidOperationException("Ce rendez-vous n’existe plus.");
                IsExistingMeeting = true;
            }
            else
            {
                var now = DateTime.Now;
                var roundedMinutes = ((now.Minute + 29) / 30) * 30;
                var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddMinutes(roundedMinutes);
                if (start.Date > now.Date) start = now.Date.AddDays(1).AddHours(9);
                meeting = new Meeting
                {
                    Id = Guid.Empty,
                    StartAt = start,
                    EndAt = start.AddHours(1),
                    ContactId = contactId
                };
                IsExistingMeeting = false;
            }

            _meetingId = meeting.Id;
            _createdAt = meeting.CreatedAt;
            Title = meeting.Title;
            MeetingDate = meeting.StartAt.Date;
            StartTime = meeting.StartAt.TimeOfDay;
            EndTime = meeting.EndAt.TimeOfDay;
            IsAllDay = meeting.IsAllDay;
            IsReminderEnabled = meeting.ReminderEnabled;
            ReminderMinutesBefore = meeting.ReminderMinutesBefore;
            SelectedReminderOption = ReminderOptions.FirstOrDefault(option => option.Minutes == ReminderMinutesBefore)
                ?? ReminderOptions.First(option => option.Minutes == 15);
            MeetingAddress = meeting.MeetingAddress ?? (string.IsNullOrWhiteSpace(meeting.Location) ? null : new AddressValue { Address = meeting.Location });
            Location = MeetingAddress?.Address ?? meeting.Location;
            Latitude = MeetingAddress?.Location?.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            Longitude = MeetingAddress?.Location?.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            Notes = meeting.Notes;
            Status = meeting.Status;
            SelectedContact = meeting.ContactId is Guid selectedId
                ? Contacts.FirstOrDefault(contact => contact.Id == selectedId)
                : null;
        }
        finally
        {
            _isLoading = false;
            IsBusy = false;
        }

        await LoadContactAddressesAsync(SelectedContact,
            prefillLocation: !IsExistingMeeting || string.IsNullOrWhiteSpace(Location),
            preserveCurrentLocation: IsExistingMeeting && !string.IsNullOrWhiteSpace(Location));
    }

    private async Task LoadContactAddressesForSelectionAsync(Client? contact)
    {
        _addressLoadCancellation?.Cancel();
        var request = new CancellationTokenSource();
        _addressLoadCancellation = request;
        try
        {
            await LoadContactAddressesAsync(
                contact,
                prefillLocation: contact is not null,
                preserveCurrentLocation: contact is null && !string.IsNullOrWhiteSpace(Location),
                request.Token);
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            // A newer contact selection superseded this address lookup.
        }
        finally
        {
            if (ReferenceEquals(_addressLoadCancellation, request))
                _addressLoadCancellation = null;
            request.Dispose();
        }
    }

    private async Task LoadContactAddressesAsync(
        Client? contact,
        bool prefillLocation,
        bool preserveCurrentLocation = false,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var currentLocation = Location;
        var currentAddress = MeetingAddress;
        AddressOptions.Clear();
        if (contact is not null)
        {
            try
            {
                var record = await _dynamicFormQueryService.GetRecordForExternalEntityAsync(contact.Id, cancellationToken);
                if (record is not null)
                {
                    var template = await _dynamicFormQueryService.GetTemplateAsync(record.Record.TemplateId, cancellationToken);
                    if (template is not null)
                    {
                        var definitions = template.Blocks.SelectMany(block => block.Fields)
                            .Concat(template.StandaloneFields)
                            .Where(field => string.Equals(field.FieldType.ToString(), "Address", StringComparison.Ordinal))
                            .ToDictionary(field => field.Id);

                        var values = record.Blocks.SelectMany(block => block.Values)
                            .Concat(record.StandaloneFields.Where(field => field.Value is not null).Select(field => field.Value!));
                        cancellationToken.ThrowIfCancellationRequested();
                        foreach (var value in values)
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            if (!definitions.TryGetValue(value.FieldDefinitionId, out var definition))
                                continue;
                            var address = ReadAddress(value.ValueJson);
                            if (!string.IsNullOrWhiteSpace(address.Address))
                                AddAddressOption($"{definition.Label} — {address.Address}", address);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // A missing dynamic record must not prevent appointment creation.
            }

            // The dynamic Address field is the canonical contact address. Use the
            // legacy Clients.Address column only for contacts that have no dynamic
            // Address value, so the picker does not show two competing address models.
            if (!AddressOptions.Any(option => !option.IsCustom) &&
                !string.IsNullOrWhiteSpace(contact.Address))
            {
                AddAddressOption(
                    $"Adresse principale — {contact.Address.Trim()}",
                    new AddressValue { Address = contact.Address.Trim() });
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        AddressOptions.Add(new MeetingAddressOption("Saisir une autre adresse…", new AddressValue(), true));
        OnPropertyChanged(nameof(HasContactAddresses));
        var existing = preserveCurrentLocation
            ? AddressOptions.FirstOrDefault(option => !option.IsCustom &&
                string.Equals(option.Address.Address, Location.Trim(), StringComparison.OrdinalIgnoreCase))
            : null;
        if (existing is not null)
            SelectedAddressOption = existing;
        else if (prefillLocation && AddressOptions.FirstOrDefault(option => !option.IsCustom) is { } first)
            SelectedAddressOption = first;
        else
            SelectedAddressOption = AddressOptions.LastOrDefault();
        if (preserveCurrentLocation)
        {
            // Loading contact address choices must never replace the appointment's
            // persisted GPS point with a text-only copy of the contact address.
            Location = currentLocation.Trim();
            MeetingAddress = currentAddress;
        }
    }

    private void AddAddressOption(string label, AddressValue address)
    {
        if (AddressOptions.Any(option => string.Equals(option.Address.Address, address.Address, StringComparison.OrdinalIgnoreCase)))
            return;
        AddressOptions.Add(new MeetingAddressOption(label, address));
    }

    private static AddressValue ReadAddress(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new AddressValue();
        try
        {
            var value = JsonSerializer.Deserialize<AddressValue>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            return value ?? new AddressValue();
        }
        catch (JsonException)
        {
            return new AddressValue { Address = json.Trim() };
        }
    }

    public async Task PickAddressOnMapAsync(CancellationToken cancellationToken = default)
    {
        var initial = MeetingAddress?.Location is { } point
            ? new LocationResult(point.Latitude, point.Longitude, Location)
            : null;
        var result = await _mapProvider.PickAsync(initial, cancellationToken);
        if (result is null) return;
        var latitudeText = result.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var longitudeText = result.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (!ClientLocationInputOperations.TryParseCoordinatePair(latitudeText, longitudeText, out _, out _))
        {
            ErrorMessage = "Le point GPS retourné par la carte est invalide.";
            return;
        }

        ErrorMessage = string.Empty;
        Location = result.Address;
        MeetingAddress = new AddressValue
        {
            Address = result.Address,
            Location = new GeoPointValue { Latitude = result.Latitude, Longitude = result.Longitude }
        };
        Latitude = result.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Longitude = result.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    public Task<IReadOnlyList<Meeting>> GetConflictsAsync(CancellationToken cancellationToken = default)
    {
        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : StartTime);
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(EndTime);
        if (Status == MeetingStatus.Cancelled || end <= start)
            return Task.FromResult<IReadOnlyList<Meeting>>([]);
        return _meetingService.GetConflictsAsync(
            start,
            end,
            _meetingId == Guid.Empty ? null : _meetingId,
            cancellationToken);
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ErrorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "Le titre du rendez-vous est obligatoire.";
            return false;
        }

        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : StartTime);
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(EndTime);
        if (!ClientLocationInputOperations.TryParseCoordinatePair(
            Latitude, Longitude, out var parsedLatitude, out var parsedLongitude))
        {
            ErrorMessage = "Les coordonnées GPS doivent être valides et contenir une latitude et une longitude.";
            return false;
        }

        if (!IsAllDay && end <= start)
        {
            ErrorMessage = "L’heure de fin doit être postérieure à l’heure de début.";
            return false;
        }

        try
        {
            IsBusy = true;
            var meeting = await _meetingService.SaveAsync(new Meeting
            {
                Id = _meetingId,
                CreatedAt = _createdAt,
                Title = Title.Trim(),
                StartAt = start,
                EndAt = end,
                IsAllDay = IsAllDay,
                ReminderEnabled = IsReminderEnabled,
                ReminderMinutesBefore = ReminderMinutesBefore,
                Location = Location,
                MeetingAddress = MeetingAddress is null && string.IsNullOrWhiteSpace(Location)
                    ? null
                    : new AddressValue
                    {
                        Address = Location.Trim(),
                        Location = parsedLatitude.HasValue && parsedLongitude.HasValue
                            ? new GeoPointValue { Latitude = parsedLatitude.Value, Longitude = parsedLongitude.Value }
                            : MeetingAddress?.Location
                    },
                Notes = Notes,
                ContactId = SelectedContact?.Id,
                Status = Status
            }, cancellationToken);
            _meetingId = meeting.Id;
            IsExistingMeeting = true;
            try
            {
                var reminderScheduled = await _reminderService.ScheduleAsync(meeting, cancellationToken);
                if (!reminderScheduled)
                    ErrorMessage = "Le rendez-vous est enregistré, mais les notifications sont désactivées sur cet appareil.";
            }
            catch (Exception reminderException)
            {
                ErrorMessage = $"Le rendez-vous est enregistré, mais le rappel n’a pas pu être programmé : {reminderException.Message}";
            }
            try
            {
                await _backupService.SaveAfterChangeAsync(cancellationToken);
            }
            catch (Exception backupException)
            {
                ErrorMessage = string.IsNullOrWhiteSpace(ErrorMessage)
                    ? $"Le rendez-vous est enregistré, mais la sauvegarde automatique a échoué : {backupException.Message}"
                    : $"{ErrorMessage} La sauvegarde automatique a également échoué : {backupException.Message}";
            }
            return true;
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        if (_meetingId == Guid.Empty) return;
        ErrorMessage = string.Empty;
        await _meetingService.DeleteAsync(_meetingId, cancellationToken);
        await _reminderService.CancelAsync(_meetingId);
        try
        {
            await _backupService.SaveAfterChangeAsync(cancellationToken);
        }
        catch (Exception backupException)
        {
            ErrorMessage = $"Le rendez-vous est supprimé, mais la sauvegarde automatique a échoué : {backupException.Message}";
        }
    }
}

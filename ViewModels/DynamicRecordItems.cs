using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.Maui.Controls;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed class DynamicRecordBlockItem(Guid blockDefinitionId, string name, IEnumerable<DynamicRecordFieldItem> fields) : ObservableObject
{
    public Guid BlockDefinitionId { get; } = blockDefinitionId;
    public bool IsListObject { get; private set; }
    public string? ListKey { get; private set; }
    public bool IsAgendaWidget => IsListObject && string.Equals(ListKey, "agenda-widget", StringComparison.OrdinalIgnoreCase);
    public bool IsAgendaHistoryList => IsListObject && string.Equals(ListKey, "agenda", StringComparison.OrdinalIgnoreCase);
    public bool IsStandaloneGroup => BlockDefinitionId == Guid.Empty && !IsListObject;
    public bool ShowBlockHeader => !IsStandaloneGroup && !IsListObject;
    public ObservableCollection<Meeting> Meetings { get; } = [];
    public bool HasMeetings => Meetings.Count > 0;
    public void OnMeetingsChanged() => OnPropertyChanged(nameof(HasMeetings));
    public bool CanAddField => IsUnlocked && !IsStandaloneGroup && !IsSystemRequired;
    private bool isFieldPaletteVisible;
    public bool IsFieldPaletteVisible
    {
        get => isFieldPaletteVisible;
        set => SetProperty(ref isFieldPaletteVisible, value);
    }
    private bool isStructureEditing;
    public bool IsStructureEditing
    {
        get => isStructureEditing;
        set
        {
            if (SetProperty(ref isStructureEditing, value))
            {
                OnPropertyChanged(nameof(CanEditBlockStructure));
                OnPropertyChanged(nameof(CanShowStructureOptions));
            }
        }
    }
    private bool isSystemRequired;
    public bool IsSystemRequired
    {
        get => isSystemRequired;
        set
        {
            if (SetProperty(ref isSystemRequired, value))
            {
                OnPropertyChanged(nameof(CanAddField));
                OnPropertyChanged(nameof(CanEditBlockStructure));
                OnPropertyChanged(nameof(CanShowStructureOptions));
                OnPropertyChanged(nameof(CanReceiveReorder));
            }
        }
    }
    private bool isDragSource;
    public bool IsDragSource
    {
        get => isDragSource;
        set => SetProperty(ref isDragSource, value);
    }
    private bool isReorderTarget;
    public bool IsReorderTarget
    {
        get => isReorderTarget;
        set
        {
            if (SetProperty(ref isReorderTarget, value))
                OnPropertyChanged(nameof(CanReceiveReorder));
        }
    }
    private bool isDropTargetEnabled;
    public bool IsDropTargetEnabled
    {
        get => isDropTargetEnabled;
        set => SetProperty(ref isDropTargetEnabled, value);
    }
    private bool isFieldEndDropTarget;
    public bool IsFieldEndDropTarget
    {
        get => isFieldEndDropTarget;
        set => SetProperty(ref isFieldEndDropTarget, value);
    }
    private bool isNoOpInsertionTarget;
    public bool IsNoOpInsertionTarget
    {
        get => isNoOpInsertionTarget;
        set => SetProperty(ref isNoOpInsertionTarget, value);
    }
    private bool isFieldDropScopeActive;
    public bool IsFieldDropScopeActive
    {
        get => isFieldDropScopeActive;
        set => SetProperty(ref isFieldDropScopeActive, value);
    }
    public bool CanEditBlockStructure => IsStructureEditing && !IsStandaloneGroup && !IsSystemRequired;
    // Required agenda sections remain protected from deletion, but their options
    // menu must still expose safe operations such as moving or copying.
    private bool canShowStructureOptions;
    public bool CanShowStructureOptions => CanEditBlockStructure || canShowStructureOptions;
    public void AllowRequiredBlockOptions() => SetProperty(ref canShowStructureOptions, true, nameof(CanShowStructureOptions));
    public bool CanReceiveReorder => IsReorderTarget && !IsSystemRequired;
    private bool isUnlocked;
    public bool IsUnlocked
    {
        get => isUnlocked;
        set
        {
            if (SetProperty(ref isUnlocked, value))
            {
                OnPropertyChanged(nameof(LockLabel));
                OnPropertyChanged(nameof(LockIndicator));
                OnPropertyChanged(nameof(LockDescription));
                OnPropertyChanged(nameof(CanAddField));
            }
        }
    }
    public string LockLabel => IsUnlocked ? "Terminer" : "Modifier";
    public string LockIndicator => IsUnlocked ? "○" : "●";
    public string LockDescription => IsStandaloneGroup
        ? (IsUnlocked ? "Verrouiller ce champ autonome" : "Déverrouiller ce champ autonome")
        : (IsUnlocked ? "Verrouiller les champs de ce bloc" : "Déverrouiller les champs de ce bloc");
    private string name = name;

    public string Name
    {
        get => name;
        set => SetProperty(ref name, value);
    }

    public ObservableCollection<DynamicRecordFieldItem> Fields { get; } = new(fields);

    public static DynamicRecordBlockItem ForList(string listKey, string title)
    {
        var item = new DynamicRecordBlockItem(Guid.Empty, title, []);
        item.IsListObject = true;
        item.ListKey = listKey;
        return item;
    }

    public bool IsLegacyAgendaHistoryOnly =>
        !IsStandaloneGroup && Fields.Count > 0 && Fields.All(item => item.IsMeetings || item.IsAgendaHistory);
}

public sealed record DropdownListOption(string Value, string Label);

public sealed partial class DynamicRecordFieldItem : ObservableObject
{
    private readonly DynamicFieldValueSerializer _serializer;
    private string value = string.Empty;
    private bool booleanValue;
    private DateTime dateValue = DateTime.Today;
    private string phoneNumber = string.Empty;
    private string countryCode = string.Empty;
    private bool isPrimaryPhone;
    private string address = string.Empty;
    private string latitude = string.Empty;
    private string longitude = string.Empty;
    private string documentPath = string.Empty;
    private Guid meetingsContactId;
    private string label;
    private bool isEditing;
    private bool isStructureProtected;
    public bool IsStructureProtected
    {
        get => isStructureProtected;
        set { if (SetProperty(ref isStructureProtected, value)) OnPropertyChanged(nameof(CanReceiveReorder)); }
    }
    private bool canEditStructure;
    public bool CanEditStructure
    {
        get => canEditStructure;
        set
        {
            if (SetProperty(ref canEditStructure, value))
                OnPropertyChanged(nameof(CanShowStructureOptions));
        }
    }
    private bool canShowStructureOptions;
    public bool CanShowStructureOptions => CanEditStructure || canShowStructureOptions;
    public void AllowProtectedStructureOptions() =>
        SetProperty(ref canShowStructureOptions, true, nameof(CanShowStructureOptions));
    public bool CanReceiveReorder => IsReorderTarget && !IsStructureProtected;
    private bool isBlockEditing;
    private bool isReorderTarget;
    private bool isDropTargetEnabled;
    private bool isDragSource;
    private bool hasSavedValue;

    public bool IsDragSource
    {
        get => isDragSource;
        set => SetProperty(ref isDragSource, value);
    }
    public bool IsReorderTarget
    {
        get => isReorderTarget;
        set { if (SetProperty(ref isReorderTarget, value)) OnPropertyChanged(nameof(CanReceiveReorder)); }
    }
    public bool IsDropTargetEnabled
    {
        get => isDropTargetEnabled;
        set => SetProperty(ref isDropTargetEnabled, value);
    }
    private bool isDropScopeActive;
    public bool IsDropScopeActive
    {
        get => isDropScopeActive;
        set => SetProperty(ref isDropScopeActive, value);
    }
    private bool isNoOpInsertionTarget;
    public bool IsNoOpInsertionTarget
    {
        get => isNoOpInsertionTarget;
        set => SetProperty(ref isNoOpInsertionTarget, value);
    }

    public DynamicRecordFieldItem(FieldDefinition definition, FieldValue? savedValue, DynamicFieldValueSerializer serializer)
    {
        Definition = definition;
        _serializer = serializer;
        label = definition.Label;
        var listConfiguration = DeserializeListDropdownOptions(definition.OptionsJson);
        IsListBackedDropdown = listConfiguration is not null;
        ListDropdownConfiguration = listConfiguration;
        Options = new ObservableCollection<string>(listConfiguration is null
            ? DeserializeOptions(definition.OptionsJson)
            : []);
        DropdownItems = new ObservableCollection<DropdownListOption>(
            Options.Select(option => new DropdownListOption(option, option)));
        optionsText = string.Join("; ", Options);
        LoadValue(savedValue?.ValueJson);
    }

    public FieldDefinition Definition { get; }
    public Guid Id => Definition.Id;
    public string Label
    {
        get => label;
        set => SetProperty(ref label, value);
    }
    public bool IsEditing
    {
        get => isEditing;
        set
        {
            if (SetProperty(ref isEditing, value))
            {
                OnPropertyChanged(nameof(IsLongTextEditing));
                OnPropertyChanged(nameof(IsSimpleEditing));
                OnPropertyChanged(nameof(IsCheckboxEditing));
                OnPropertyChanged(nameof(IsDateEditing));
                OnPropertyChanged(nameof(IsDateSet));
                OnPropertyChanged(nameof(IsDropdownEditing));
                OnPropertyChanged(nameof(IsAddressEditing));
                OnPropertyChanged(nameof(IsGeoPointEditing));
                OnPropertyChanged(nameof(IsDocumentEditing));
                OnPropertyChanged(nameof(IsDocumentReadOnly));
                OnPropertyChanged(nameof(IsValueReadOnly));
                OnPropertyChanged(nameof(IsEmailReadOnly));
                OnPropertyChanged(nameof(IsUrlReadOnly));
            }
        }
    }
    public bool IsBlockEditing
    {
        get => isBlockEditing;
        set
        {
            if (SetProperty(ref isBlockEditing, value))
            {
                OnPropertyChanged(nameof(IsValueReadOnly));
                OnPropertyChanged(nameof(IsEmailReadOnly));
                OnPropertyChanged(nameof(IsUrlReadOnly));
            }
        }
    }

    public FieldType FieldType => Definition.FieldType;
    public ObservableCollection<string> Options { get; }
    public ObservableCollection<DropdownListOption> DropdownItems { get; } = [];
    public bool IsListBackedDropdown { get; private set; }
    public ListDropdownOptions? ListDropdownConfiguration { get; private set; }
    private string optionsText = string.Empty;
    public string OptionsText { get => optionsText; set => SetProperty(ref optionsText, value); }

    public void SetOptions(IReadOnlyList<string> options)
    {
        Options.Clear();
        foreach (var option in options) Options.Add(option);
        Definition.OptionsJson = JsonSerializer.Serialize(options);
        IsListBackedDropdown = false;
        ListDropdownConfiguration = null;
        DropdownItems.Clear();
        foreach (var option in options)
            DropdownItems.Add(new DropdownListOption(option, option));
        OptionsText = string.Join("; ", options);
        OnPropertyChanged(nameof(IsListBackedDropdown));
    }

    public void SetListDropdownOptions(IReadOnlyList<DropdownListOption> options)
    {
        if (!IsListBackedDropdown)
            return;
        DropdownItems.Clear();
        foreach (var option in options)
            DropdownItems.Add(option);
        if (!string.IsNullOrWhiteSpace(Value) &&
            !DropdownItems.Any(option => string.Equals(option.Value, Value, StringComparison.OrdinalIgnoreCase)))
            DropdownItems.Add(new DropdownListOption(Value, "Élément indisponible"));
        Options.Clear();
        foreach (var option in options)
            Options.Add(option.Label);
        OnPropertyChanged(nameof(SelectedDropdownItem));
        OnPropertyChanged(nameof(HasDisplayValue));
        NotifyDisplayValueChanged();
    }
    public bool IsLongText => FieldType is FieldType.LongText or FieldType.Comment;
    public bool IsLongTextEditing => IsLongText && IsEditing;
    public bool IsSimple => !IsLongText && !IsCheckbox && !IsDate && !IsDropdown && !IsPhone && !IsAddress && !IsGeoPoint && !IsDocument && !IsMeetings && !IsAgendaHistory;
    public bool IsSimpleEditing => IsSimple && IsEditing;
    public bool IsCheckbox => FieldType == FieldType.Checkbox;
    public bool IsCheckboxEditing => IsCheckbox && IsEditing;
    public bool IsDate => FieldType == FieldType.Date;
    public bool IsDateEditing => IsDate && IsEditing;
    public bool IsDropdown => FieldType == FieldType.Dropdown;
    public bool IsDropdownEditing => IsDropdown && IsEditing;
    public string Icon => FieldType switch
    {
        FieldType.Address or FieldType.GeoPoint => "map_pin.svg",
        FieldType.Phone => "phone_call.svg",
        FieldType.Email => "mail.svg",
        FieldType.Url => "link.svg",
        FieldType.Document => "file_text.svg",
        FieldType.Comment or FieldType.LongText => "message_circle.svg",
        FieldType.Meetings or FieldType.AgendaHistory => "calendar_days.svg",
        FieldType.Dropdown => "layers.svg",
        _ => "file_text.svg"
    };
    public bool IsPhone => FieldType == FieldType.Phone;
    public bool IsEmail => FieldType == FieldType.Email;
    public bool IsUrl => FieldType == FieldType.Url;
    public bool HasEmailValue => IsEmail && !string.IsNullOrWhiteSpace(Value);
    public bool HasUrlValue => IsUrl && !string.IsNullOrWhiteSpace(Value);
    public bool IsEmailReadOnly => IsEmail && !IsEditing;
    public bool IsUrlReadOnly => IsUrl && !IsEditing;
    public bool IsAddress => FieldType == FieldType.Address;
    public bool IsAddressEditing => IsAddress && IsEditing;
    public bool IsGeoPoint => FieldType == FieldType.GeoPoint;
    public bool IsGeoPointEditing => IsGeoPoint && IsEditing;
    public bool IsDocument => FieldType == FieldType.Document;
    public bool IsMeetings => FieldType == FieldType.Meetings;
    public bool IsAgendaHistory => FieldType == FieldType.AgendaHistory;
    public bool IsLegacyAgendaField => IsMeetings || IsAgendaHistory;
    public ObservableCollection<AgendaHistoryPreviewItem> AgendaHistoryRecords { get; } = [];
    public bool HasAgendaHistoryRecords => AgendaHistoryRecords.Count > 0;
    [ObservableProperty] private string agendaHistoryError = string.Empty;
    [ObservableProperty] private bool isAgendaHistoryLoading;
    public void OnAgendaHistoryChanged() => OnPropertyChanged(nameof(HasAgendaHistoryRecords));
    public Keyboard InputKeyboard => FieldType switch
    {
        FieldType.Number => Keyboard.Numeric,
        FieldType.Email => Keyboard.Email,
        FieldType.Url => Keyboard.Url,
        _ => Keyboard.Default
    };
    public bool HasDocumentValue => IsDocument && !string.IsNullOrWhiteSpace(DocumentPath);
    public bool IsDocumentReadOnly => IsDocument && !IsEditing;
    public bool HasMeetings => Meetings.Count > 0;
    public ObservableCollection<Meeting> Meetings { get; } = [];
    public Guid MeetingsContactId { get => meetingsContactId; set => SetProperty(ref meetingsContactId, value); }
    public void OnMeetingsChanged() => OnPropertyChanged(nameof(HasMeetings));
    public bool IsDocumentEditing => IsDocument && IsEditing;
    public bool HasMapAction => IsAddress || IsGeoPoint;
    public bool HasPhoneValue => IsPhone && !string.IsNullOrWhiteSpace(PhoneNumber);
    public string DisplayValue => FieldType switch
    {
        FieldType.ShortText or FieldType.LongText or FieldType.Email or FieldType.Url => Value,
        FieldType.Phone => string.Join(" ", new[] { CountryCode, PhoneNumber }.Where(item => !string.IsNullOrWhiteSpace(item))),
        FieldType.Address => BuildAddressDisplayValue(),
        FieldType.GeoPoint => BuildGeoPointDisplayValue(),
        FieldType.Document => System.IO.Path.GetFileName(DocumentPath),
        FieldType.Dropdown => DropdownItems.FirstOrDefault(option => option.Value == Value)?.Label ?? Value,
        FieldType.Meetings => HasMeetings ? $"{Meetings.Count} rendez-vous" : string.Empty,
        FieldType.AgendaHistory => HasAgendaHistoryRecords ? $"{AgendaHistoryRecords.Count} rendez-vous" : string.Empty,
        FieldType.Checkbox => hasSavedValue ? BooleanValue ? "Oui" : "Non" : string.Empty,
        FieldType.Date => hasSavedValue ? DateValue.ToString("d", CultureInfo.CurrentCulture) : string.Empty,
        _ => Value
    };
    public bool HasDisplayValue => !string.IsNullOrWhiteSpace(DisplayValue);
    // All populated values share the same read-only display; address editing keeps its dedicated inputs.
    public bool IsValueReadOnly => !IsMeetings && !IsAgendaHistory && !IsDocument && !IsEditing;

    public string Value
    {
        get => value;
        set
        {
            if (SetProperty(ref this.value, value))
            {
                hasSavedValue = !string.IsNullOrWhiteSpace(value);
                OnPropertyChanged(nameof(DropdownValue));
                OnPropertyChanged(nameof(SelectedDropdownItem));
                OnPropertyChanged(nameof(HasEmailValue));
                OnPropertyChanged(nameof(HasUrlValue));
                NotifyDisplayValueChanged();
            }
        }
    }

    public string? DropdownValue
    {
        get => IsDropdown ? Value : null;
        set
        {
            if (IsDropdown)
                Value = value ?? string.Empty;
        }
    }

    public DropdownListOption? SelectedDropdownItem
    {
        get => IsDropdown ? DropdownItems.FirstOrDefault(option => option.Value == Value) : null;
        set
        {
            if (IsDropdown)
                Value = value?.Value ?? string.Empty;
        }
    }

    public void UpdateTextValue(string? text) => Value = text ?? string.Empty;

    public bool BooleanValue
    {
        get => booleanValue;
        set
        {
            if (SetProperty(ref booleanValue, value))
            {
                hasSavedValue = true;
                NotifyDisplayValueChanged();
            }
        }
    }
    public bool IsDateSet
    {
        get => IsDate && hasSavedValue;
        set
        {
            if (IsDate && hasSavedValue != value)
            {
                hasSavedValue = value;
                OnPropertyChanged();
                NotifyDisplayValueChanged();
            }
        }
    }
    public DateTime DateValue
    {
        get => dateValue;
        set
        {
            if (SetProperty(ref dateValue, value))
            {
                hasSavedValue = true;
                OnPropertyChanged(nameof(IsDateSet));
                NotifyDisplayValueChanged();
            }
        }
    }
    public string PhoneNumber
    {
        get => phoneNumber;
        set
        {
            if (SetProperty(ref phoneNumber, value))
            {
                OnPropertyChanged(nameof(HasPhoneValue));
                NotifyDisplayValueChanged();
            }
        }
    }
    public string CountryCode
    {
        get => countryCode;
        set
        {
            if (SetProperty(ref countryCode, value))
            {
                OnPropertyChanged(nameof(HasPhoneValue));
                NotifyDisplayValueChanged();
            }
        }
    }
    public bool IsPrimaryPhone { get => isPrimaryPhone; set => SetProperty(ref isPrimaryPhone, value); }
    public string Address
    {
        get => address;
        set
        {
            if (SetProperty(ref address, value))
            {
                NotifyDisplayValueChanged();
            }
        }
    }
    public string Latitude
    {
        get => latitude;
        set
        {
            if (SetProperty(ref latitude, value))
            {
                NotifyDisplayValueChanged();
            }
        }
    }
    public string Longitude
    {
        get => longitude;
        set
        {
            if (SetProperty(ref longitude, value))
            {
                NotifyDisplayValueChanged();
            }
        }
    }
    public string DocumentPath
    {
        get => documentPath;
        set
        {
            if (SetProperty(ref documentPath, value))
            {
                OnPropertyChanged(nameof(HasDocumentValue));
                NotifyDisplayValueChanged();
            }
        }
    }

    public string SerializeValue() => FieldType switch
    {
        FieldType.ShortText or FieldType.LongText or FieldType.Email or FieldType.Url =>
            _serializer.Serialize(new TextValue { Text = Value }),
        FieldType.Phone => _serializer.Serialize(new PhoneNumberValue { CountryCode = CountryCode, Number = PhoneNumber, IsPrimary = IsPrimaryPhone }),
        FieldType.Address => _serializer.Serialize(new AddressValue
        {
            Address = Address,
            Location = TryGetCoordinates(out var latitude, out var longitude)
                ? new GeoPointValue { Latitude = latitude, Longitude = longitude }
                : null
        }),
        FieldType.GeoPoint => TryGetCoordinates(out var geoLatitude, out var geoLongitude) &&
                              geoLatitude is >= -90 and <= 90 && geoLongitude is >= -180 and <= 180
            ? _serializer.Serialize(new GeoPointValue { Latitude = geoLatitude, Longitude = geoLongitude })
            : string.Empty,
        FieldType.Comment => _serializer.Serialize(new CommentValue { Text = Value }),
        FieldType.Document => _serializer.Serialize(new DocumentValue { FilePath = DocumentPath, FileName = System.IO.Path.GetFileName(DocumentPath) }),
        FieldType.Meetings or FieldType.AgendaHistory => string.Empty,
        FieldType.Checkbox => JsonSerializer.Serialize(BooleanValue),
        FieldType.Date => hasSavedValue ? JsonSerializer.Serialize(DateValue) : string.Empty,
        _ => JsonSerializer.Serialize(Value)
    };

    public void RestoreSerializedValue(string? json)
    {
        value = string.Empty;
        booleanValue = false;
        dateValue = DateTime.Today;
        phoneNumber = string.Empty;
        countryCode = string.Empty;
        isPrimaryPhone = false;
        address = string.Empty;
        latitude = string.Empty;
        longitude = string.Empty;
        documentPath = string.Empty;
        hasSavedValue = false;

        OnPropertyChanged(nameof(Value));
        OnPropertyChanged(nameof(BooleanValue));
        OnPropertyChanged(nameof(DateValue));
        OnPropertyChanged(nameof(IsDateSet));
        OnPropertyChanged(nameof(PhoneNumber));
        OnPropertyChanged(nameof(CountryCode));
        OnPropertyChanged(nameof(IsPrimaryPhone));
        OnPropertyChanged(nameof(Address));
        OnPropertyChanged(nameof(Latitude));
        OnPropertyChanged(nameof(Longitude));
        OnPropertyChanged(nameof(DocumentPath));

        LoadValue(json);
        NotifyDisplayValueChanged();
    }

    private void LoadValue(string? json)
    {
        if (IsMeetings || IsAgendaHistory)
            return;

        if (string.IsNullOrWhiteSpace(json))
        {
            return;
        }

        hasSavedValue = true;
        try
        {
            switch (FieldType)
            {
                case FieldType.ShortText:
                case FieldType.LongText:
                case FieldType.Email:
                case FieldType.Url:
                case FieldType.Number:
                case FieldType.Dropdown:
                    Value = _serializer.DeserializeTextValue(json);
                    break;
                case FieldType.Phone:
                    if (json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    {
                        var phone = _serializer.Deserialize<PhoneNumberValue>(json);
                        CountryCode = phone?.CountryCode ?? string.Empty;
                        PhoneNumber = phone?.Number ?? string.Empty;
                        IsPrimaryPhone = phone?.IsPrimary ?? false;
                    }
                    else
                    {
                        PhoneNumber = _serializer.DeserializeTextValue(json);
                    }
                    break;
                case FieldType.Address:
                    if (json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    {
                        var addressValue = DeserializeAddressValue(json);
                        Address = addressValue.Address;
                        Latitude = addressValue.Location?.Latitude.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                        Longitude = addressValue.Location?.Longitude.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                    }
                    else
                    {
                        Address = _serializer.DeserializeTextValue(json);
                    }
                    break;
                case FieldType.GeoPoint:
                    if (json.TrimStart().StartsWith("{", StringComparison.Ordinal))
                    {
                        var point = _serializer.Deserialize<GeoPointValue>(json);
                        Latitude = point?.Latitude.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                        Longitude = point?.Longitude.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                    }
                    else
                    {
                        var coordinates = _serializer.DeserializeTextValue(json).Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                        if (coordinates.Length == 2)
                        {
                            Latitude = coordinates[0];
                            Longitude = coordinates[1];
                        }
                    }
                    break;
                case FieldType.Comment:
                    Value = json.TrimStart().StartsWith("{", StringComparison.Ordinal)
                        ? _serializer.Deserialize<CommentValue>(json)?.Text ?? string.Empty
                        : _serializer.DeserializeTextValue(json);
                    break;
                case FieldType.Document:
                    DocumentPath = json.TrimStart().StartsWith("{", StringComparison.Ordinal)
                        ? _serializer.Deserialize<DocumentValue>(json)?.FilePath ?? string.Empty
                        : _serializer.DeserializeTextValue(json);
                    break;
                case FieldType.Meetings:
                    break;
                case FieldType.Checkbox:
                    var checkboxText = _serializer.DeserializeTextValue(json);
                    BooleanValue = bool.TryParse(checkboxText, out var checkboxValue)
                        ? checkboxValue
                        : string.Equals(checkboxText, "oui", StringComparison.OrdinalIgnoreCase);
                    break;
                case FieldType.Date:
                    var dateText = _serializer.DeserializeTextValue(json);
                    if (DateTime.TryParse(dateText, CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateValue) ||
                        DateTime.TryParse(dateText, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dateValue))
                        DateValue = dateValue;
                    else
                        DateValue = JsonSerializer.Deserialize<DateTime>(json);
                    break;
                default:
                    Value = JsonSerializer.Deserialize<string>(json) ?? string.Empty;
                    break;
            }

        }
        catch (JsonException)
        {
            Value = json;
        }
    }

    private string BuildAddressDisplayValue()
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Address))
        {
            parts.Add(Address);
        }

        if (TryGetCoordinates(out var latitude, out var longitude))
        {
            parts.Add($"GPS : {latitude.ToString(CultureInfo.InvariantCulture)}, {longitude.ToString(CultureInfo.InvariantCulture)}");
        }
        else
        {
            if (!string.IsNullOrWhiteSpace(Latitude)) parts.Add($"Latitude : {Latitude}");
            if (!string.IsNullOrWhiteSpace(Longitude)) parts.Add($"Longitude : {Longitude}");
        }

        return string.Join(", ", parts);
    }

    private string BuildGeoPointDisplayValue()
    {
        return string.Join(", ", new[] { Latitude, Longitude }.Where(item => !string.IsNullOrWhiteSpace(item)));
    }

    private AddressValue DeserializeAddressValue(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            return new AddressValue();
        }

        static string ReadString(JsonElement element, string propertyName)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    return property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString() ?? string.Empty
                        : string.Empty;
                }
            }

            return string.Empty;
        }

        // New format stores one free-text address. Legacy components are
        // folded into it on read, without keeping obsolete fields in the model.
        var address = ReadString(root, "Address");
        if (string.IsNullOrWhiteSpace(address))
        {
            var street = ReadString(root, "Street");
            var number = ReadString(root, "Number");
            if (!string.IsNullOrWhiteSpace(street))
            {
                var streetText = !string.IsNullOrWhiteSpace(number) &&
                    !street.StartsWith(number, StringComparison.OrdinalIgnoreCase)
                    ? $"{number} {street}"
                    : street;
                var parts = new List<string> { streetText };
                foreach (var propertyName in new[] { "PostalCode", "City", "Country" })
                {
                    var part = ReadString(root, propertyName);
                    if (!string.IsNullOrWhiteSpace(part) &&
                        !streetText.Contains(part, StringComparison.OrdinalIgnoreCase))
                    {
                        parts.Add(part);
                    }
                }

                address = string.Join(", ", parts);
            }
        }

        GeoPointValue? location = null;
        foreach (var property in root.EnumerateObject())
        {
            if (string.Equals(property.Name, "Location", StringComparison.OrdinalIgnoreCase) &&
                property.Value.ValueKind == JsonValueKind.Object)
            {
                location = _serializer.Deserialize<GeoPointValue>(property.Value.GetRawText());
                break;
            }
        }

        return new AddressValue { Address = address, Location = location };
    }

    private void NotifyDisplayValueChanged()
    {
        OnPropertyChanged(nameof(DisplayValue));
        OnPropertyChanged(nameof(HasDisplayValue));
        OnPropertyChanged(nameof(IsValueReadOnly));
    }

    public bool TryGetCoordinates(out double latitude, out double longitude)
    {
        var isValid = ClientLocationInputOperations.TryParseCoordinatePair(
            Latitude, Longitude, out var parsedLatitude, out var parsedLongitude);
        latitude = parsedLatitude ?? 0d;
        longitude = parsedLongitude ?? 0d;
        return isValid && parsedLatitude.HasValue && parsedLongitude.HasValue;
    }

    private static ListDropdownOptions? DeserializeListDropdownOptions(string optionsJson)
    {
        try
        {
            using var document = JsonDocument.Parse(optionsJson);
            var configuration = document.RootElement.ValueKind == JsonValueKind.Object
                ? JsonSerializer.Deserialize<ListDropdownOptions>(optionsJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                : null;
            return configuration is { LabelFieldDefinitionId: var fieldId } &&
                   fieldId != Guid.Empty &&
                   (configuration.ListDefinitionId != Guid.Empty || configuration.ListTemplateId != Guid.Empty)
                ? configuration
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IReadOnlyList<string> DeserializeOptions(string optionsJson)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(optionsJson) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static double ParseCoordinate(string text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;
}

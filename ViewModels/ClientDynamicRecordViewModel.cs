using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;
using UltimateManager.Application.DynamicForms;

namespace UltimateManager.ViewModels;

public sealed class ClientDynamicRecordViewModel(
    IDynamicFormService formService,
    IDynamicFieldValueSerializer serializer,
    IMapProvider mapProvider,
    IAutomaticBackupService automaticBackupService,
    IMeetingService? meetingService = null,
    IDynamicFormQueries? formQueries = null,
    IDynamicFormCommands? formCommands = null) : ObservableObject
{
    private readonly IDynamicFormService _formService = formService;
    private readonly IDynamicFormQueries? _formQueries = formQueries;
    private readonly IDynamicFormCommands? _formCommands = formCommands;
    private readonly IDynamicFieldValueSerializer _serializer = serializer;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;
    private readonly IMeetingService? _meetingService = meetingService;
    private Guid _recordId;
    private Guid _templateId;
    private Guid _externalEntityId;
    private bool _isDraft;
    private readonly Dictionary<Guid, string> _initialFieldValues = [];
    private readonly Dictionary<Guid, string> _draftValuesByLogicalId = [];
    private readonly Dictionary<(FieldType Type, string Label), string> _draftValuesByField = [];

    public ObservableCollection<DynamicRecordBlockItem> Blocks { get; } = [];

    public string TemplateName { get; private set; } = string.Empty;

    public Guid TemplateId => _templateId;

    public Guid RecordId => _recordId;

    public bool IsDraft => _isDraft;

    public bool IsBusy { get; private set; }

    public IReadOnlyDictionary<Guid, string> CaptureFieldValues() => Blocks
        .SelectMany(block => block.Fields)
        .Where(field => !field.IsMeetings)
        .ToDictionary(field => field.Id, field => field.SerializeValue());

    public void BeginEditing()
    {
        _initialFieldValues.Clear();
        foreach (var field in Blocks.SelectMany(block => block.Fields))
        {
            field.IsEditing = true;
            _initialFieldValues[field.Id] = field.SerializeValue();
        }
    }

    public void EndEditing()
    {
        foreach (var field in Blocks.SelectMany(block => block.Fields))
        {
            field.IsEditing = false;
        }
    }

    private static TemplateDefinition MapTemplate(DynamicTemplateDto template) =>
        new()
        {
            Template = new EntityTemplate
            {
                Id = template.Id,
                Name = template.Name,
                EntityType = template.EntityType,
                OwnerClientId = template.OwnerClientId,
                IsSystem = template.IsSystem,
                IsReusable = template.IsReusable
            },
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

    private static EntityRecordModel MapRecord(DynamicRecordDto record, Guid templateId) =>
        new()
        {
            Record = new EntityRecord
            {
                Id = record.Id,
                TemplateId = templateId,
                ExternalEntityId = record.ExternalEntityId,
                EntityType = record.EntityType
            },
            Blocks = record.Blocks.Select(block => new BlockInstanceModel
            {
                Block = new BlockInstance
                {
                    Id = block.Id,
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.DefinitionId,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Values = block.Values.Select(value => new FieldValue
                {
                    EntityRecordId = record.Id,
                    FieldDefinitionId = value.FieldDefinitionId,
                    ValueJson = value.ValueJson
                }).ToList()
            }).ToList()
        };

    public async Task LoadForClientAsync(Guid clientId, CancellationToken cancellationToken = default)
    {
        if (_formQueries is null)
            throw new InvalidOperationException("Le port de lecture DynamicForms n'est pas configuré.");

        var record = await _formQueries.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche dynamique du contact n'est pas initialisée.");
        if (record.TemplateId == Guid.Empty)
            throw new InvalidOperationException("La fiche dynamique ne référence aucun modèle valide.");

        await LoadAsync(MapRecord(record, record.TemplateId), cancellationToken);
    }

    public async Task LoadAsync(Guid clientId, Guid templateId, CancellationToken cancellationToken = default)
    {
        if (_formCommands is not null && _formQueries is not null)
        {
            var recordId = await _formCommands.GetOrCreateRecordAsync(clientId, templateId, cancellationToken);
            var recordDto = await _formQueries.GetRecordAsync(recordId, cancellationToken)
                ?? throw new InvalidOperationException("La fiche dynamique créée ou récupérée est introuvable.");
            await LoadAsync(MapRecord(recordDto, templateId), cancellationToken);
            return;
        }

        // Compatibility path for legacy composition roots and isolated test doubles.
        var legacyRecord = await _formService.GetOrCreateRecordAsync(clientId, templateId, cancellationToken);
        await LoadAsync(legacyRecord, cancellationToken);
    }

    public async Task LoadAsync(EntityRecordModel record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            var templateDto = _formQueries is null
                ? null
                : await _formQueries.GetTemplateAsync(record.Record.TemplateId, cancellationToken);
            var persistedRecordDto = _formQueries is null
                ? null
                : await _formQueries.GetRecordAsync(record.Record.Id, cancellationToken);

            var template = templateDto is null
                ? await _formService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
                    ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.")
                : MapTemplate(templateDto);
            var persistedRecord = persistedRecordDto is null ? record : MapRecord(persistedRecordDto, record.Record.TemplateId);

            _recordId = persistedRecord.Record.Id;
            _externalEntityId = persistedRecord.Record.ExternalEntityId;
            _isDraft = false;
            _templateId = template.Template.Id;
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            _initialFieldValues.Clear();
            foreach (var block in template.Blocks.OrderBy(item => item.Block.DisplayOrder))
            {
                var instance = persistedRecord.Blocks.FirstOrDefault(item => item.Block.BlockDefinitionId == block.Block.Id);
                // Older backups/restores may contain duplicate rows for the same field.
                // Keep the newest value instead of throwing and taking down the contact page.
                var values = instance?.Values
                    .GroupBy(value => value.FieldDefinitionId)
                    .ToDictionary(
                        group => group.Key,
                        group => group.Last()) ?? [];
                var definitions = block.Fields.OrderBy(field => field.DisplayOrder).Select(field => new FieldDefinition
                {
                    Id = field.Id,
                    LogicalId = field.LogicalId,
                    BlockDefinitionId = block.Block.Id,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }).ToList();
                var fields = definitions
                    .Select(field => new DynamicRecordFieldItem(field,
                        values.TryGetValue(field.Id, out var savedValue)
                            ? new FieldValue { FieldDefinitionId = savedValue.FieldDefinitionId, ValueJson = savedValue.ValueJson }
                            : null,
                        _serializer))
                    .ToList();
                var addressField = fields.FirstOrDefault(field => field.IsAddress);
                var legacyGeoPoint = definitions.FirstOrDefault(field => field.FieldType == FieldType.GeoPoint);
                if (addressField is not null && legacyGeoPoint is not null &&
                    !addressField.TryGetCoordinates(out _, out _) &&
                    values.TryGetValue(legacyGeoPoint.Id, out var geoValue))
                {
                    var point = _serializer.Deserialize<GeoPointValue>(geoValue.ValueJson);
                    if (point is not null)
                    {
                        addressField.Latitude = point.Latitude.ToString(CultureInfo.InvariantCulture);
                        addressField.Longitude = point.Longitude.ToString(CultureInfo.InvariantCulture);
                    }
                }
                var blockItem = new DynamicRecordBlockItem(
                    block.Block.Id,
                    block.Block.Name,
                    fields);
                Blocks.Add(blockItem);
                foreach (var field in blockItem.Fields)
                {
                    field.IsEditing = false;
                    _initialFieldValues[field.Id] = field.SerializeValue();
                }
            }

            await RefreshMeetingsAsync(persistedRecord.Record.ExternalEntityId, cancellationToken);
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    public async Task LoadDraftAsync(TemplateDefinition template, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        cancellationToken.ThrowIfCancellationRequested();
        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            if (_isDraft)
            {
                var currentFields = Blocks.SelectMany(block => block.Fields).ToList();
                var ambiguousKeys = currentFields
                    .GroupBy(GetDraftFieldKey)
                    .Where(group => group.Key.Label.Length > 0 && group.Count() > 1)
                    .Select(group => group.Key)
                    .ToList();
                foreach (var key in ambiguousKeys)
                {
                    _draftValuesByField.Remove(key);
                }

                foreach (var group in currentFields.GroupBy(GetDraftFieldKey)
                             .Where(group => group.Key.Label.Length > 0 && group.Count() == 1))
                {
                    _draftValuesByField[group.Key] = group.Single().SerializeValue();
                }

                var ambiguousLogicalIds = currentFields
                    .GroupBy(field => field.Definition.LogicalId)
                    .Where(group => group.Key == Guid.Empty || group.Count() > 1)
                    .Select(group => group.Key)
                    .ToHashSet();
                foreach (var logicalId in ambiguousLogicalIds)
                {
                    _draftValuesByLogicalId.Remove(logicalId);
                }

                foreach (var group in currentFields
                             .GroupBy(field => field.Definition.LogicalId)
                             .Where(group => group.Key != Guid.Empty && group.Count() == 1))
                {
                    _draftValuesByLogicalId[group.Key] = group.Single().SerializeValue();
                }
            }

            _recordId = Guid.Empty;
            _externalEntityId = Guid.Empty;
            _isDraft = true;
            _templateId = template.Template.Id;
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            _initialFieldValues.Clear();
            var logicalIdsByFieldId = template.Blocks.SelectMany(block => block.Fields)
                .Where(field => field.LogicalId != Guid.Empty)
                .GroupBy(field => field.LogicalId)
                .Where(group => group.Count() == 1)
                .Select(group => group.Single())
                .ToDictionary(field => field.Id, field => field.LogicalId);
            var uniqueLegacyKeysByFieldId = template.Blocks.SelectMany(block => block.Fields)
                .Select(field => (Field: field, Key: GetDraftFieldKey(field.FieldType, field.Label)))
                .Where(item => item.Key.Label.Length > 0)
                .GroupBy(item => item.Key)
                .Where(group => group.Count() == 1)
                .Select(group => group.Single())
                .ToDictionary(item => item.Field.Id, item => item.Key);
            foreach (var block in template.Blocks.OrderBy(item => item.Block.DisplayOrder))
            {
                var fieldDefinitions = block.Fields.OrderBy(field => field.DisplayOrder).ToList();
                var blockItem = new DynamicRecordBlockItem(
                    block.Block.Id,
                    block.Block.Name,
                    fieldDefinitions.Select(field =>
                    {
                        FieldValue? savedValue = null;
                        if (logicalIdsByFieldId.TryGetValue(field.Id, out var logicalId) &&
                            _draftValuesByLogicalId.TryGetValue(logicalId, out var logicalValue))
                        {
                            savedValue = new FieldValue { ValueJson = logicalValue };
                        }
                        else
                        {
                            // Compatibility for independently authored legacy templates.
                            if (uniqueLegacyKeysByFieldId.TryGetValue(field.Id, out var legacyKey) &&
                                _draftValuesByField.TryGetValue(legacyKey, out var legacyValue))
                            {
                                savedValue = new FieldValue { ValueJson = legacyValue };
                            }
                        }
                        return new DynamicRecordFieldItem(field, savedValue, _serializer);
                    }));
                Blocks.Add(blockItem);
                foreach (var field in blockItem.Fields)
                {
                    _initialFieldValues[field.Id] = field.SerializeValue();
                }
            }
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    public TemplateDefinition CaptureDraftTemplate(string name, string entityType = "Client")
    {
        if (!_isDraft)
        {
            throw new InvalidOperationException("La fiche affichée n’est pas un brouillon.");
        }

        return new TemplateDefinition
        {
            Template = new EntityTemplate { Id = _templateId, Name = name, EntityType = entityType },
            Blocks = Blocks.Select((block, blockOrder) => new BlockDefinitionModel
            {
                Block = new BlockDefinition
                {
                    Id = block.BlockDefinitionId,
                    Name = block.Name,
                    DisplayOrder = blockOrder
                },
                Fields = block.Fields.Select((field, fieldOrder) => new FieldDefinition
                {
                    Id = field.Id,
                    LogicalId = field.Definition.LogicalId,
                    BlockDefinitionId = block.BlockDefinitionId,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = fieldOrder,
                    OptionsJson = field.Definition.OptionsJson
                }).ToList()
            }).ToList()
        };
    }

    public IReadOnlyDictionary<Guid, string> CaptureDraftValues() => _isDraft
        ? Blocks.SelectMany(block => block.Fields).Where(field => !field.IsMeetings).ToDictionary(field => field.Id, field => field.SerializeValue())
        : throw new InvalidOperationException("La fiche affichée n’est pas un brouillon.");

    public void ResetDraft()
    {
        if (!_isDraft)
        {
            return;
        }

        _isDraft = false;
        _recordId = Guid.Empty;
        _externalEntityId = Guid.Empty;
        _templateId = Guid.Empty;
        Blocks.Clear();
        _initialFieldValues.Clear();
        _draftValuesByField.Clear();
        _draftValuesByLogicalId.Clear();
    }

    public Task RefreshMeetingsAsync(CancellationToken cancellationToken = default) =>
        RefreshMeetingsAsync(_externalEntityId, cancellationToken);

    private async Task RefreshMeetingsAsync(Guid contactId, CancellationToken cancellationToken)
    {
        var fields = Blocks.SelectMany(block => block.Fields).Where(field => field.IsMeetings).ToList();
        if (fields.Count == 0) return;

        IReadOnlyList<Meeting> meetings = _meetingService is null || contactId == Guid.Empty
            ? []
            : await _meetingService.GetForContactAsync(contactId, cancellationToken);
        foreach (var field in fields)
        {
            field.MeetingsContactId = contactId;
            field.Meetings.Clear();
            foreach (var meeting in meetings.OrderBy(item => item.StartAt))
                field.Meetings.Add(meeting);
            field.OnMeetingsChanged();
        }
    }

    public string ValidateRequiredFields()
    {
        foreach (var field in Blocks.SelectMany(block => block.Fields))
        {
            var value = field.Value?.Trim() ?? string.Empty;
            if (field.FieldType == FieldType.Number && value.Length > 0 &&
                !decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out _) &&
                !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                return $"Le champ « {field.Label} » doit contenir un nombre valide.";

            if (field.FieldType == FieldType.Email && value.Length > 0)
            {
                try { _ = new System.Net.Mail.MailAddress(value); }
                catch (FormatException) { return $"L’adresse email du champ « {field.Label} » est invalide."; }
            }

            if (field.FieldType == FieldType.Url && value.Length > 0)
            {
                var urlToValidate = value.Contains("://", StringComparison.Ordinal) ? value : $"https://{value}";
                if (!Uri.TryCreate(urlToValidate, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    return $"L’URL du champ « {field.Label} » est invalide.";
            }

            if (field.FieldType == FieldType.Dropdown && value.Length > 0 &&
                !field.Options.Contains(value, StringComparer.OrdinalIgnoreCase))
                return $"La valeur du champ « {field.Label} » ne figure plus dans ses options.";

        }
        return string.Empty;
    }

    public async Task<bool> SaveAsync(
        CancellationToken cancellationToken = default,
        bool persistAllValues = false)
    {
        if (IsBusy)
        {
            return false;
        }

        if (_isDraft)
        {
            return true;
        }

        if (_recordId == Guid.Empty)
        {
            return false;
        }

        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            var pendingValues = new Dictionary<Guid, string>();
            foreach (var field in Blocks.SelectMany(block => block.Fields))
            {
                if (field.IsMeetings) continue;
                var serializedValue = field.SerializeValue();
                if (!persistAllValues &&
                    _initialFieldValues.TryGetValue(field.Id, out var initialValue) &&
                    string.Equals(initialValue, serializedValue, StringComparison.Ordinal))
                {
                    continue;
                }

                pendingValues[field.Id] = serializedValue;
            }

            if (pendingValues.Count > 0)
            {
                if (_formCommands is null)
                {
                    // Compatibility path for the standalone regression harness and
                    // older composition roots; MAUI uses the Application write port.
                    await _formService.SaveFieldValuesAsync(_recordId, pendingValues, cancellationToken);
                }
                else
                {
                    await _formCommands.SaveFieldValuesAsync(_recordId, pendingValues, cancellationToken);
                }
                foreach (var (fieldId, value) in pendingValues)
                {
                    _initialFieldValues[fieldId] = value;
                }

                await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
            }

            return true;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
    }

    public async Task PickLocationAsync(DynamicRecordFieldItem field)
    {
        var latitude = double.TryParse(field.Latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat) ? lat : (double?)null;
        var longitude = double.TryParse(field.Longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon) ? lon : (double?)null;
        var initial = latitude.HasValue && longitude.HasValue
            ? new LocationResult(latitude.Value, longitude.Value, field.Address)
            : null;
        var result = await _mapProvider.PickAsync(initial);
        if (result is null)
        {
            return;
        }

        await MainThread.InvokeOnMainThreadAsync(() =>
        {
            field.Latitude = result.Latitude.ToString(CultureInfo.InvariantCulture);
            field.Longitude = result.Longitude.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(result.Address))
            {
                field.Address = result.Address;
            }
        });
    }

    public async Task OpenExternalFieldAsync(DynamicRecordFieldItem field)
    {
        if (field.IsEmail && !string.IsNullOrWhiteSpace(field.Value))
        {
            await Launcher.Default.OpenAsync($"mailto:{field.Value.Trim()}");
            return;
        }

        if (field.IsUrl && !string.IsNullOrWhiteSpace(field.Value))
        {
            var value = field.Value.Trim();
            if (!value.Contains("://", StringComparison.Ordinal)) value = $"https://{value}";
            if (Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                await Launcher.Default.OpenAsync(uri.ToString());
        }
    }

    public async Task OpenInMapAsync(DynamicRecordFieldItem field)
    {
        var query = field.TryGetCoordinates(out var latitude, out var longitude)
            ? $"{latitude.ToString(CultureInfo.InvariantCulture)},{longitude.ToString(CultureInfo.InvariantCulture)}"
            : field.Address;
        if (string.IsNullOrWhiteSpace(query))
        {
            return;
        }

        var url = $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(query)}";
        await Launcher.Default.OpenAsync(url);
    }

    public async Task AddFieldAsync(
        DynamicRecordBlockItem block,
        FieldType fieldType,
        string? label,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            var definition = new FieldDefinition
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = block.BlockDefinitionId,
                Label = label?.Trim() ?? string.Empty,
                FieldType = fieldType,
                DisplayOrder = block.Fields.Count,
                OptionsJson = fieldType == FieldType.Dropdown ? JsonSerializer.Serialize(new[] { "Option 1", "Option 2" }) : "[]"
            };
            var draftField = new DynamicRecordFieldItem(definition, null, _serializer)
            {
                MeetingsContactId = _externalEntityId
            };
            block.Fields.Add(draftField);
            return;
        }

        FieldDefinition field;
        var optionsJson = fieldType == FieldType.Dropdown
            ? JsonSerializer.Serialize(new[] { "Option 1", "Option 2" })
            : "[]";
        if (_formCommands is null)
        {
            field = await _formService.AddFieldAsync(
                block.BlockDefinitionId, label?.Trim() ?? string.Empty, fieldType, cancellationToken);
            if (fieldType == FieldType.Dropdown)
            {
                field.OptionsJson = optionsJson;
                await _formService.UpdateFieldAsync(field, cancellationToken);
            }
        }
        else
        {
            var created = await _formCommands.AddFieldAsync(
                block.BlockDefinitionId, label?.Trim() ?? string.Empty, fieldType, "[]", cancellationToken);
            field = new FieldDefinition
            {
                Id = created.Id,
                LogicalId = created.LogicalId,
                BlockDefinitionId = block.BlockDefinitionId,
                Label = created.Label,
                FieldType = created.FieldType,
                DisplayOrder = created.DisplayOrder,
                OptionsJson = created.OptionsJson
            };
            if (fieldType == FieldType.Dropdown)
                await _formCommands.UpdateFieldAsync(field.Id, field.Label, field.FieldType,
                    field.DisplayOrder, optionsJson, cancellationToken);
            field.OptionsJson = optionsJson;
        }
        var fieldItem = new DynamicRecordFieldItem(field, null, _serializer)
        {
            MeetingsContactId = _externalEntityId
        };
        block.Fields.Add(fieldItem);
        if (fieldType == FieldType.Meetings)
            await RefreshMeetingsAsync(_externalEntityId, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task<DynamicRecordBlockItem> AddBlockAsync(
        string? name,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            var draftBlock = new BlockDefinition
            {
                Id = Guid.NewGuid(),
                TemplateId = _templateId,
                Name = string.IsNullOrWhiteSpace(name) ? "Nouveau bloc" : name.Trim(),
                DisplayOrder = Blocks.Count
            };
            var draftItem = new DynamicRecordBlockItem(draftBlock.Id, draftBlock.Name, []);
            Blocks.Add(draftItem);
            return draftItem;
        }

        var blockName = string.IsNullOrWhiteSpace(name) ? "Nouveau bloc" : name.Trim();
        var createdBlock = _formCommands is null
            ? null
            : await _formCommands.AddBlockAsync(_templateId, blockName, cancellationToken);
        var legacyBlock = createdBlock is null
            ? await _formService.AddBlockAsync(_templateId, blockName, cancellationToken)
            : null;
        var item = new DynamicRecordBlockItem(
            createdBlock?.Id ?? legacyBlock!.Id,
            createdBlock?.Name ?? legacyBlock!.Name, []);
        Blocks.Add(item);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return item;
    }

    public Task SaveBackupAfterChangeAsync(CancellationToken cancellationToken = default) =>
        _automaticBackupService.SaveAfterChangeAsync(cancellationToken);

    public async Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default)
    {
        if (_formQueries is null)
            return await _formService.GetBlockTemplatesAsync(cancellationToken);

        var templates = await _formQueries.GetBlockTemplatesAsync(cancellationToken);
        return templates.Select(template => new BlockTemplateDefinition
        {
            Template = new BlockTemplate
            {
                Id = template.Id,
                Name = template.Name,
                BlockName = template.BlockName
            },
            Fields = template.Fields.Select(field => new BlockTemplateField
            {
                Id = field.Id,
                BlockTemplateId = template.Id,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = field.DisplayOrder,
                OptionsJson = field.OptionsJson
            }).ToArray()
        }).ToArray();
    }

    public async Task UpdateFieldOptionsAsync(
        DynamicRecordFieldItem field,
        string optionsText,
        CancellationToken cancellationToken = default)
    {
        if (!field.IsDropdown) return;
        var options = optionsText.Split([';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(option => !string.IsNullOrWhiteSpace(option))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (options.Count < 2)
            throw new InvalidOperationException("Une liste déroulante doit contenir au moins deux options.");

        field.SetOptions(options);
        if (!_isDraft)
        {
            if (_formCommands is null)
                await _formService.UpdateFieldAsync(field.Definition, cancellationToken);
            else
                await _formCommands.UpdateFieldAsync(field.Id, field.Label, field.FieldType,
                    field.Definition.DisplayOrder, field.Definition.OptionsJson, cancellationToken);
        }
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }


    public async Task<DynamicRecordBlockItem> AddBlockFromTemplateAsync(
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            var sourceDto = _formQueries is null
                ? null
                : (await _formQueries.GetBlockTemplatesAsync(cancellationToken))
                    .FirstOrDefault(item => item.Id == blockTemplateId);
            var sourceLegacy = sourceDto is null && _formQueries is null
                ? await _formService.GetBlockTemplateAsync(blockTemplateId, cancellationToken)
                : null;
            if (sourceDto is null && sourceLegacy is null)
                throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");
            var block = new BlockDefinition
            {
                Id = Guid.NewGuid(),
                TemplateId = _templateId,
                Name = sourceDto?.BlockName ?? sourceLegacy!.Template.BlockName,
                DisplayOrder = Blocks.Count
            };
            var sourceFields = sourceDto is not null
                ? sourceDto.Fields.Select(field => new { field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson })
                : sourceLegacy!.Fields.Select(field => new { field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson });
            var fields = sourceFields.OrderBy(field => field.DisplayOrder).Select(field =>
            {
                var definition = new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = block.Id,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                };
                return new DynamicRecordFieldItem(definition, null, _serializer)
                {
                    MeetingsContactId = _externalEntityId
                };
            }).ToList();
            var draftItem = new DynamicRecordBlockItem(block.Id, block.Name, fields);
            Blocks.Add(draftItem);
            return draftItem;
        }

        DynamicBlockDto? createdBlock = _formCommands is null
            ? null
            : await _formCommands.AddBlockFromTemplateAsync(_templateId, blockTemplateId, cancellationToken);
        var legacyModel = createdBlock is null
            ? await _formService.AddBlockFromTemplateAsync(_templateId, blockTemplateId, cancellationToken)
            : null;
        var item = new DynamicRecordBlockItem(
            createdBlock?.Id ?? legacyModel!.Block.Id,
            createdBlock?.Name ?? legacyModel!.Block.Name,
            (createdBlock?.Fields ?? legacyModel!.Fields.Select(field => new DynamicFieldDto(
                field.Id, field.LogicalId, field.Label, field.FieldType, field.DisplayOrder, field.OptionsJson)).ToArray())
                .OrderBy(field => field.DisplayOrder)
                .Select(field => new DynamicRecordFieldItem(new FieldDefinition
                {
                    Id = field.Id,
                    LogicalId = field.LogicalId,
                    BlockDefinitionId = createdBlock?.Id ?? legacyModel!.Block.Id,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = field.DisplayOrder,
                    OptionsJson = field.OptionsJson
                }, null, _serializer)
                {
                    MeetingsContactId = _externalEntityId
                }));
        Blocks.Add(item);
        if (item.Fields.Any(field => field.IsMeetings))
            await RefreshMeetingsAsync(_externalEntityId, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return item;
    }

    public async Task SaveBlockAsTemplateAsync(
        DynamicRecordBlockItem block,
        string name,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (_formCommands is null)
        {
            var fields = block.Fields.Select(field => field.Definition).ToList();
            await _formService.SaveBlockTemplateAsync(name, block.Name, fields, cancellationToken);
        }
        else
        {
            var fields = block.Fields.Select((field, index) => new DynamicBlockTemplateFieldInput(
                field.Label, field.FieldType, index, field.Definition.OptionsJson)).ToArray();
            await _formCommands.SaveBlockTemplateAsync(name, block.Name, fields, cancellationToken);
        }
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveBlockAsync(
        DynamicRecordBlockItem block,
        int offset,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            MoveLocalItem(Blocks, block, offset);
            return;
        }

        if (_formCommands is null)
            await _formService.MoveBlockAsync(_templateId, block.BlockDefinitionId, offset, cancellationToken);
        else
            await _formCommands.MoveBlockAsync(_templateId, block.BlockDefinitionId, offset, cancellationToken);
        var index = Blocks.IndexOf(block);
        var target = Math.Clamp(index + offset, 0, Blocks.Count - 1);
        if (index >= 0 && index != target)
        {
            Blocks.Move(index, target);
        }

        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteBlockAsync(
        DynamicRecordBlockItem block,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            Blocks.Remove(block);
            return;
        }

        if (_formCommands is null)
            await _formService.DeleteBlockAsync(block.BlockDefinitionId, cancellationToken);
        else
            await _formCommands.DeleteBlockAsync(block.BlockDefinitionId, cancellationToken);
        Blocks.Remove(block);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteFieldAsync(
        DynamicRecordBlockItem block,
        DynamicRecordFieldItem field,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            block.Fields.Remove(field);
            return;
        }

        if (_formCommands is null)
            await _formService.DeleteFieldAsync(field.Id, cancellationToken);
        else
            await _formCommands.DeleteFieldAsync(field.Id, cancellationToken);
        block.Fields.Remove(field);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveFieldAsync(
        DynamicRecordBlockItem block,
        DynamicRecordFieldItem field,
        int offset,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            MoveLocalItem(block.Fields, field, offset);
            return;
        }

        if (_formCommands is null)
            await _formService.MoveFieldAsync(block.BlockDefinitionId, field.Id, offset, cancellationToken);
        else
            await _formCommands.MoveFieldAsync(block.BlockDefinitionId, field.Id, offset, cancellationToken);
        var index = block.Fields.IndexOf(field);
        var target = Math.Clamp(index + offset, 0, block.Fields.Count - 1);
        if (index != target)
        {
            block.Fields.RemoveAt(index);
            block.Fields.Insert(target, field);
        }

        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task SaveTemplateChangesAsync(CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            return;
        }

        if (_formCommands is null || _formQueries is null)
        {
            var legacyTemplate = await _formService.GetTemplateAsync(_templateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
            foreach (var blockItem in Blocks)
            {
                var block = legacyTemplate.Blocks.FirstOrDefault(item => item.Block.Id == blockItem.BlockDefinitionId)?.Block;
                if (block is null) continue;
                block.Name = blockItem.Name.Trim();
                await _formService.UpdateBlockAsync(block, cancellationToken);
                var currentFields = legacyTemplate.Blocks.First(item => item.Block.Id == block.Id).Fields;
                foreach (var fieldItem in blockItem.Fields)
                {
                    var field = currentFields.FirstOrDefault(item => item.Id == fieldItem.Id);
                    if (field is null) continue;
                    field.Label = fieldItem.Label.Trim();
                    await _formService.UpdateFieldAsync(field, cancellationToken);
                }
            }
        }
        else
        {
            var template = await _formQueries!.GetTemplateAsync(_templateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
            foreach (var blockItem in Blocks)
            {
                var block = template.Blocks.FirstOrDefault(item => item.Id == blockItem.BlockDefinitionId);
                if (block is null) continue;
                await _formCommands.UpdateBlockAsync(block.Id, blockItem.Name.Trim(),
                    Blocks.IndexOf(blockItem), cancellationToken);
                foreach (var fieldItem in blockItem.Fields)
                {
                    var field = block.Fields.FirstOrDefault(item => item.Id == fieldItem.Id);
                    if (field is null) continue;
                    await _formCommands.UpdateFieldAsync(field.Id, fieldItem.Label.Trim(), fieldItem.FieldType,
                        blockItem.Fields.IndexOf(fieldItem), fieldItem.Definition.OptionsJson, cancellationToken);
                }
            }
        }
    }

    private static void MoveLocalItem<T>(ObservableCollection<T> items, T item, int offset)
    {
        var index = items.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        var target = Math.Clamp(index + offset, 0, items.Count - 1);
        if (index != target)
        {
            items.Move(index, target);
        }
    }

    private static (FieldType Type, string Label) GetDraftFieldKey(DynamicRecordFieldItem field) =>
        GetDraftFieldKey(field.FieldType, field.Label);

    private static (FieldType Type, string Label) GetDraftFieldKey(FieldType fieldType, string? label) =>
        (fieldType, string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim().ToUpperInvariant());
}

public sealed class DynamicRecordBlockItem(Guid blockDefinitionId, string name, IEnumerable<DynamicRecordFieldItem> fields) : ObservableObject
{
    public Guid BlockDefinitionId { get; } = blockDefinitionId;
    private string name = name;

    public string Name
    {
        get => name;
        set => SetProperty(ref name, value);
    }

    public ObservableCollection<DynamicRecordFieldItem> Fields { get; } = new(fields);
}

public sealed class DynamicRecordFieldItem : ObservableObject
{
    private readonly IDynamicFieldValueSerializer _serializer;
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
    private bool hasSavedValue;

    public DynamicRecordFieldItem(FieldDefinition definition, FieldValue? savedValue, IDynamicFieldValueSerializer serializer)
    {
        Definition = definition;
        _serializer = serializer;
        label = definition.Label;
        Options = new ObservableCollection<string>(DeserializeOptions(definition.OptionsJson));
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
    public FieldType FieldType => Definition.FieldType;
    public ObservableCollection<string> Options { get; }
    private string optionsText = string.Empty;
    public string OptionsText { get => optionsText; set => SetProperty(ref optionsText, value); }

    public void SetOptions(IReadOnlyList<string> options)
    {
        Options.Clear();
        foreach (var option in options) Options.Add(option);
        Definition.OptionsJson = JsonSerializer.Serialize(options);
        OptionsText = string.Join("; ", options);
    }
    public bool IsLongText => FieldType is FieldType.LongText or FieldType.Comment;
    public bool IsLongTextEditing => IsLongText && IsEditing;
    public bool IsSimple => !IsLongText && !IsCheckbox && !IsDate && !IsDropdown && !IsPhone && !IsAddress && !IsGeoPoint && !IsDocument && !IsMeetings;
    public bool IsSimpleEditing => IsSimple && IsEditing;
    public bool IsCheckbox => FieldType == FieldType.Checkbox;
    public bool IsCheckboxEditing => IsCheckbox && IsEditing;
    public bool IsDate => FieldType == FieldType.Date;
    public bool IsDateEditing => IsDate && IsEditing;
    public bool IsDropdown => FieldType == FieldType.Dropdown;
    public bool IsDropdownEditing => IsDropdown && IsEditing;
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

    public bool HasRequiredValue => FieldType switch
    {
        FieldType.ShortText or FieldType.LongText or FieldType.Email or FieldType.Url or FieldType.Dropdown or FieldType.Comment =>
            !string.IsNullOrWhiteSpace(Value),
        FieldType.Number => decimal.TryParse(Value, NumberStyles.Number, CultureInfo.CurrentCulture, out _) ||
                            decimal.TryParse(Value, NumberStyles.Number, CultureInfo.InvariantCulture, out _),
        FieldType.Phone => !string.IsNullOrWhiteSpace(PhoneNumber),
        FieldType.Address => !string.IsNullOrWhiteSpace(Address) || TryGetCoordinates(out _, out _),
        FieldType.GeoPoint => TryGetCoordinates(out var lat, out var lon) && lat is >= -90 and <= 90 && lon is >= -180 and <= 180,
        FieldType.Document => HasDocumentValue,
        FieldType.Meetings => HasMeetings,
        FieldType.Date => hasSavedValue,
        FieldType.Checkbox => true,
        _ => false
    };
    public bool IsDocumentEditing => IsDocument && IsEditing;
    public bool HasMapAction => IsAddress || IsGeoPoint;
    public bool HasPhoneValue => IsPhone && !string.IsNullOrWhiteSpace(PhoneNumber);
    public string DisplayValue => FieldType switch
    {
        FieldType.ShortText or FieldType.LongText or FieldType.Email or FieldType.Url => Value,
        FieldType.Phone => string.Join(" ", new[] { CountryCode, PhoneNumber }.Where(item => !string.IsNullOrWhiteSpace(item))),
        FieldType.Address => BuildAddressDisplayValue(),
        FieldType.GeoPoint => BuildGeoPointDisplayValue(),
        FieldType.Document => Path.GetFileName(DocumentPath),
        FieldType.Meetings => HasMeetings ? $"{Meetings.Count} rendez-vous" : string.Empty,
        FieldType.Checkbox => hasSavedValue ? BooleanValue ? "Oui" : "Non" : string.Empty,
        FieldType.Date => hasSavedValue ? DateValue.ToString("d", CultureInfo.CurrentCulture) : string.Empty,
        _ => Value
    };
    public bool HasDisplayValue => !string.IsNullOrWhiteSpace(DisplayValue);
    // All populated values share the same read-only display; address editing keeps its dedicated inputs.
    public bool IsValueReadOnly => !IsMeetings && !IsDocument && !IsEditing && HasDisplayValue;

    public string Value
    {
        get => value;
        set
        {
            if (SetProperty(ref this.value, value))
            {
                hasSavedValue = !string.IsNullOrWhiteSpace(value);
                OnPropertyChanged(nameof(DropdownValue));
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
            {
                Value = value ?? string.Empty;
            }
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
        FieldType.Document => _serializer.Serialize(new DocumentValue { FilePath = DocumentPath, FileName = Path.GetFileName(DocumentPath) }),
        FieldType.Meetings => string.Empty,
        FieldType.Checkbox => JsonSerializer.Serialize(BooleanValue),
        FieldType.Date => hasSavedValue ? JsonSerializer.Serialize(DateValue) : string.Empty,
        _ => JsonSerializer.Serialize(Value)
    };

    private void LoadValue(string? json)
    {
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
        var latitudeValid = double.TryParse(Latitude, NumberStyles.Float, CultureInfo.InvariantCulture, out latitude);
        var longitudeValid = double.TryParse(Longitude, NumberStyles.Float, CultureInfo.InvariantCulture, out longitude);
        return latitudeValid && longitudeValid;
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

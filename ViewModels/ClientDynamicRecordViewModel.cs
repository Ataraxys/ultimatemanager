using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed class ClientDynamicRecordViewModel(
    IClientDynamicRecordEditingService formService,
    DynamicFieldValueSerializer serializer,
    IMapProvider mapProvider,
    IAutomaticBackupService automaticBackupService,
    IMeetingService? meetingService = null) : ObservableObject
{
    private readonly IClientDynamicRecordEditingService _formService = formService;
    private readonly DynamicFieldValueSerializer _serializer = serializer;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;
    private readonly IMeetingService? _meetingService = meetingService;
    private Guid _recordId;
    private Guid _templateId;
    private Guid _externalEntityId;
    private bool _isDraft;
    private List<DynamicFormTemplatePage> _pages = [];
    private readonly Dictionary<Guid, string> _initialFieldValues = [];
    private readonly Dictionary<Guid, DynamicRecordBlockItem> _standaloneDisplayItems = [];
    private readonly Dictionary<(FieldType Type, string Label), string> _draftValuesByField = [];
    private sealed record StructureSnapshot(
        TemplateDefinition Template,
        IReadOnlyDictionary<Guid, string> Values,
        IReadOnlySet<Guid> UnlockedBlockIds,
        Guid SelectedPageId);

    private readonly Stack<StructureSnapshot> _undoHistory = [];
    private readonly Stack<StructureSnapshot> _redoHistory = [];
    private const int MaximumHistoryEntries = 50;
    private int _structureChangeDepth;

    private sealed class StructureChangeScope(Action onDispose) : IDisposable
    {
        private Action? _onDispose = onDispose;
        public void Dispose() => Interlocked.Exchange(ref _onDispose, null)?.Invoke();
    }

    public IDisposable BeginStructureChange()
    {
        if (!_isDraft)
            return new StructureChangeScope(static () => { });

        if (_structureChangeDepth == 0)
            PushStructureUndo();

        _structureChangeDepth++;
        return new StructureChangeScope(() =>
        {
            _structureChangeDepth = Math.Max(0, _structureChangeDepth - 1);
        });
    }

    public event EventHandler? StructureHistoryChanged;

    public bool CanUndoStructure => _isDraft && _undoHistory.Count > 0;
    public bool CanRedoStructure => _isDraft && _redoHistory.Count > 0;

    private void NotifyStructureHistoryChanged()
    {
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        StructureHistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private StructureSnapshot CreateStructureSnapshot() =>
        new(CaptureDraftTemplate(TemplateName), CaptureDraftValues(),
            Blocks.Where(block => block.IsUnlocked).Select(block => block.BlockDefinitionId).ToHashSet(),
            SelectedPageId);

    private void PushStructureUndo()
    {
        if (!_isDraft || _structureChangeDepth > 0) return;
        _undoHistory.Push(CreateStructureSnapshot());
        while (_undoHistory.Count > MaximumHistoryEntries)
        {
            var retained = _undoHistory.Take(MaximumHistoryEntries).Reverse().ToArray();
            _undoHistory.Clear();
            foreach (var snapshot in retained) _undoHistory.Push(snapshot);
        }
        _redoHistory.Clear();
        NotifyStructureHistoryChanged();
    }

    public bool UndoStructure()
    {
        if (!CanUndoStructure) return false;
        _redoHistory.Push(CreateStructureSnapshot());
        RestoreStructureSnapshot(_undoHistory.Pop());
        NotifyStructureHistoryChanged();
        return true;
    }

    public bool RedoStructure()
    {
        if (!CanRedoStructure) return false;
        _undoHistory.Push(CreateStructureSnapshot());
        RestoreStructureSnapshot(_redoHistory.Pop());
        NotifyStructureHistoryChanged();
        return true;
    }

    private void RestoreStructureSnapshot(StructureSnapshot snapshot)
    {
        var template = snapshot.Template;
        TemplateName = template.Template.Name;
        _templateId = template.Template.Id;
        _pages = template.Pages.ToList();
        Blocks.Clear();
        StandaloneFields.Clear();
        _standaloneDisplayItems.Clear();

        foreach (var block in template.Blocks.OrderBy(item => item.Block.DisplayOrder))
        {
            var fields = block.Fields.OrderBy(field => field.DisplayOrder).Select(definition =>
            {
                var item = new DynamicRecordFieldItem(definition, null, _serializer)
                {
                    MeetingsContactId = _externalEntityId
                };
                item.RestoreSerializedValue(snapshot.Values.GetValueOrDefault(definition.Id));
                item.IsEditing = false;
                return item;
            }).ToList();
            Blocks.Add(new DynamicRecordBlockItem(block.Block.Id, block.Block.Name, fields)
            {
                IsUnlocked = snapshot.UnlockedBlockIds.Contains(block.Block.Id)
            });
        }

        foreach (var definition in template.StandaloneFields.OrderBy(field => field.DisplayOrder))
        {
            var item = new DynamicRecordFieldItem(definition, null, _serializer)
            {
                MeetingsContactId = _externalEntityId
            };
            item.RestoreSerializedValue(snapshot.Values.GetValueOrDefault(definition.Id));
            item.IsEditing = false;
            StandaloneFields.Add(item);
        }

        SelectedPageId = _pages.Any(page => page.Id == snapshot.SelectedPageId)
            ? snapshot.SelectedPageId
            : _pages.FirstOrDefault()?.Id ?? Guid.Empty;
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
        _ = RefreshMeetingsAsync();
    }

    public ObservableCollection<DynamicRecordBlockItem> Blocks { get; } = [];

    public ObservableCollection<DynamicRecordFieldItem> StandaloneFields { get; } = [];

    private IEnumerable<DynamicRecordFieldItem> AllFields => Blocks.SelectMany(block => block.Fields).Concat(StandaloneFields);

    public IReadOnlyList<DynamicRecordBlockItem> DisplayBlocks
    {
        get
        {
            var page = _pages.FirstOrDefault(item => item.Id == SelectedPageId);
            if (page is null)
                return Blocks.Concat(StandaloneFields.Select(GetStandaloneDisplayItem)).ToList();

            var blocksById = Blocks.ToDictionary(block => block.BlockDefinitionId);
            var fieldsById = StandaloneFields.ToDictionary(standaloneField => standaloneField.Id);
            var orderedItems = new List<DynamicRecordBlockItem>();

            foreach (var item in page.Items.OrderBy(item => item.DisplayOrder))
            {
                if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                    item.BlockId is Guid blockId &&
                    blocksById.TryGetValue(blockId, out var block))
                {
                    orderedItems.Add(block);
                }
                else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                         item.FieldId is Guid fieldId &&
                         fieldsById.TryGetValue(fieldId, out var standaloneField))
                {
                    orderedItems.Add(GetStandaloneDisplayItem(standaloneField));
                }
            }

            // Only show definitions that are not assigned to any page as a fallback.
            // Items assigned to another page must not leak into the selected page.
            var placedBlockIds = _pages.SelectMany(item => item.Items)
                .Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) && item.BlockId.HasValue)
                .Select(item => item.BlockId!.Value)
                .ToHashSet();
            foreach (var block in Blocks.Where(item => !placedBlockIds.Contains(item.BlockDefinitionId)))
            {
                if (!orderedItems.Contains(block))
                    orderedItems.Add(block);
            }

            var placedStandaloneFieldIds = _pages.SelectMany(item => item.Items)
                .Where(item => string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) && item.FieldId.HasValue)
                .Select(item => item.FieldId!.Value)
                .ToHashSet();
            foreach (var standaloneField in StandaloneFields.Where(item => !placedStandaloneFieldIds.Contains(item.Id)))
            {
                var displayItem = GetStandaloneDisplayItem(standaloneField);
                if (!orderedItems.Contains(displayItem))
                    orderedItems.Add(displayItem);
            }

            return orderedItems;
        }
    }

    private DynamicRecordBlockItem GetStandaloneDisplayItem(DynamicRecordFieldItem standaloneField)
    {
        if (!_standaloneDisplayItems.TryGetValue(standaloneField.Id, out var item) ||
            !ReferenceEquals(item.Fields.FirstOrDefault(), standaloneField))
        {
            item = new DynamicRecordBlockItem(Guid.Empty, string.Empty, [standaloneField]);
            _standaloneDisplayItems[standaloneField.Id] = item;
        }

        return item;
    }

    public void SetPages(IReadOnlyList<DynamicFormTemplatePage> pages, Guid selectedPageId, bool recordHistory = true)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (recordHistory && _isDraft && !_pages.SequenceEqual(pages)) PushStructureUndo();
        _pages = pages.OrderBy(page => page.DisplayOrder).ToList();
        SelectedPageId = _pages.Any(page => page.Id == selectedPageId)
            ? selectedPageId
            : _pages.FirstOrDefault()?.Id ?? Guid.Empty;
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
    }

    private void EnsureAllDefinitionsPlaced(TemplateDefinition template)
    {
        if (_pages.Count == 0)
            _pages.Add(new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, []));

        var assignedBlocks = _pages.SelectMany(page => page.Items)
            .Where(item => item.BlockId.HasValue)
            .Select(item => item.BlockId!.Value)
            .ToHashSet();
        var assignedFields = _pages.SelectMany(page => page.Items)
            .Where(item => item.FieldId.HasValue)
            .Select(item => item.FieldId!.Value)
            .ToHashSet();
        var additions = template.Blocks
            .Where(block => !assignedBlocks.Contains(block.Block.Id))
            .Select(block => new DynamicFormTemplatePageItem("Block", block.Block.Id, null, 0))
            .Concat((template.StandaloneFields ?? [])
                .Where(field => !assignedFields.Contains(field.Id))
                .Select(field => new DynamicFormTemplatePageItem("Field", null, field.Id, 0)))
            .ToList();
        if (additions.Count == 0)
            return;

        var firstPage = _pages[0];
        _pages[0] = firstPage with
        {
            Items = firstPage.Items.Concat(additions.Select((item, index) =>
                item with { DisplayOrder = firstPage.Items.Count + index })).ToArray()
        };
    }

    public void SelectPage(Guid pageId)
    {
        if (_pages.All(page => page.Id != pageId) || SelectedPageId == pageId)
            return;
        SelectedPageId = pageId;
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
    }

    public string TemplateName { get; private set; } = string.Empty;

    public Guid TemplateId => _templateId;

    public Guid RecordId => _recordId;

    public bool IsDraft => _isDraft;

    public Guid SelectedPageId { get; private set; }

    public IReadOnlyList<DynamicFormTemplatePage> Pages => _pages;

    public bool IsBusy { get; private set; }

    public IReadOnlyDictionary<Guid, string> CaptureFieldValues() => AllFields
        .Where(field => !field.IsMeetings)
        .ToDictionary(field => field.Id, field => field.SerializeValue());

    public void BeginEditing()
    {
        _initialFieldValues.Clear();
        foreach (var field in AllFields)
        {
            field.IsEditing = true;
            _initialFieldValues[field.Id] = field.SerializeValue();
        }
    }

    public void BeginEditing(DynamicRecordFieldItem selectedField)
    {
        ArgumentNullException.ThrowIfNull(selectedField);
        if (!AllFields.Contains(selectedField))
            throw new InvalidOperationException("Ce champ n'appartient pas à la fiche actuellement ouverte.");

        _initialFieldValues.Clear();
        foreach (var field in AllFields)
        {
            field.IsEditing = ReferenceEquals(field, selectedField);
            _initialFieldValues[field.Id] = field.SerializeValue();
        }
    }

    public void EndEditing()
    {
        foreach (var field in AllFields)
        {
            field.IsEditing = false;
            field.IsBlockEditing = false;
        }
    }

    public void RestoreFieldValues(IReadOnlyDictionary<Guid, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (var field in AllFields)
        {
            field.RestoreSerializedValue(values.GetValueOrDefault(field.Id));
        }

        _initialFieldValues.Clear();
        foreach (var field in AllFields.Where(field => !field.IsMeetings))
            _initialFieldValues[field.Id] = field.SerializeValue();
    }

    public async Task LoadAsync(Guid clientId, Guid templateId, CancellationToken cancellationToken = default)
    {
        var record = await _formService.GetOrCreateRecordAsync(clientId, templateId, cancellationToken);
        await LoadAsync(record, cancellationToken);
    }

    public async Task LoadAsync(EntityRecordModel record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        var template = await _formService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
        await LoadAsync(record, template, cancellationToken);
    }

    public async Task LoadAsync(
        EntityRecordModel record,
        TemplateDefinition template,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(template);
        if (record.Record.TemplateId != template.Template.Id)
            throw new InvalidOperationException("Le modèle fourni ne correspond pas à la fiche.");
        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            _recordId = record.Record.Id;
            _externalEntityId = record.Record.ExternalEntityId;
            _isDraft = false;
            _templateId = template.Template.Id;
            _pages = template.Pages.OrderBy(page => page.DisplayOrder).ToList();
            EnsureAllDefinitionsPlaced(template);
            SelectedPageId = _pages.FirstOrDefault()?.Id ?? Guid.Empty;
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(DisplayBlocks));
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            StandaloneFields.Clear();
            _standaloneDisplayItems.Clear();
            _initialFieldValues.Clear();
            foreach (var block in template.Blocks)
            {
                var instance = record.Blocks.FirstOrDefault(item => item.Block.BlockDefinitionId == block.Block.Id);
                var values = instance?.Values.ToDictionary(value => value.FieldDefinitionId) ?? [];
                var fields = block.Fields
                    .Select(field => new DynamicRecordFieldItem(field, values.GetValueOrDefault(field.Id), _serializer))
                    .ToList();
                var addressField = fields.FirstOrDefault(field => field.IsAddress);
                var legacyGeoPoint = block.Fields.FirstOrDefault(field => field.FieldType == FieldType.GeoPoint);
                if (addressField is not null && legacyGeoPoint is not null && values.TryGetValue(legacyGeoPoint.Id, out var geoValue) &&
                    !addressField.TryGetCoordinates(out _, out _))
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

            foreach (var standalone in record.StandaloneFields)
            {
                var field = new DynamicRecordFieldItem(
                    standalone.Definition, standalone.Value, _serializer);
                field.IsEditing = false;
                StandaloneFields.Add(field);
                _initialFieldValues[field.Id] = field.SerializeValue();
            }

            await RefreshMeetingsAsync(record.Record.ExternalEntityId, cancellationToken);
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsBusy));
        }
    }


    /// <summary>
    /// Starts an in-memory structure-editing session for an existing contact.
    /// Unlike a new-contact draft, this keeps the real record and external entity IDs
    /// so meeting fields remain bound to the same contact while persistence is paused.
    /// </summary>
    public async Task LoadStructureDraftAsync(
        EntityRecordModel record,
        TemplateDefinition template,
        CancellationToken cancellationToken = default)
    {
        await LoadAsync(record, template, cancellationToken);
        _isDraft = true;
        _undoHistory.Clear();
        _redoHistory.Clear();
        NotifyStructureHistoryChanged();
        foreach (var field in AllFields)
            field.IsEditing = false;
        OnPropertyChanged(nameof(IsDraft));
    }

    public async Task LoadDraftAsync(TemplateDefinition template, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        cancellationToken.ThrowIfCancellationRequested();
        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        try
        {
            _undoHistory.Clear();
            _redoHistory.Clear();
            NotifyStructureHistoryChanged();
            if (_isDraft)
            {
                var currentFields = AllFields.ToList();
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
            }

            _recordId = Guid.Empty;
            _externalEntityId = Guid.Empty;
            _isDraft = true;
            _templateId = template.Template.Id;
            _pages = template.Pages.OrderBy(page => page.DisplayOrder).ToList();
            if (_pages.Count == 0)
                _pages.Add(new DynamicFormTemplatePage(Guid.NewGuid(), "Général", 0, []));
            if (!_pages.Any(page => page.Items.Count > 0))
            {
                var initialItems = template.Blocks.Select((block, index) =>
                    new DynamicFormTemplatePageItem("Block", block.Block.Id, null, index))
                    .Concat(template.StandaloneFields.Select((field, index) =>
                        new DynamicFormTemplatePageItem("Field", null, field.Id, template.Blocks.Count + index)))
                    .ToArray();
                _pages[0] = _pages[0] with { Items = initialItems };
            }
            SelectedPageId = _pages[0].Id;
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(DisplayBlocks));
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            StandaloneFields.Clear();
            _standaloneDisplayItems.Clear();
            _initialFieldValues.Clear();
            var fieldKeysById = template.Blocks.SelectMany(block => block.Fields)
                .Concat(template.StandaloneFields)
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
                        var savedValue = fieldKeysById.TryGetValue(field.Id, out var key) &&
                                         _draftValuesByField.TryGetValue(key, out var valueJson)
                            ? new FieldValue { ValueJson = valueJson }
                            : null;
                        return new DynamicRecordFieldItem(field, savedValue, _serializer)
                        {
                            IsEditing = true
                        };
                    }))
                {
                    IsUnlocked = true
                };
                Blocks.Add(blockItem);
                foreach (var field in blockItem.Fields)
                {
                    _initialFieldValues[field.Id] = field.SerializeValue();
                }
            }

            foreach (var definition in template.StandaloneFields.OrderBy(field => field.DisplayOrder))
            {
                var savedValue = fieldKeysById.TryGetValue(definition.Id, out var key) &&
                                 _draftValuesByField.TryGetValue(key, out var valueJson)
                    ? new FieldValue { ValueJson = valueJson }
                    : null;
                var field = new DynamicRecordFieldItem(definition, savedValue, _serializer)
                {
                    IsEditing = true
                };
                StandaloneFields.Add(field);
                _initialFieldValues[field.Id] = field.SerializeValue();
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
            Pages = _pages.ToList(),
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
                    BlockDefinitionId = block.BlockDefinitionId,
                    Label = field.Label,
                    FieldType = field.FieldType,
                    DisplayOrder = fieldOrder,
                    OptionsJson = field.Definition.OptionsJson
                }).ToList()
            }).ToList(),
            StandaloneFields = StandaloneFields.Select((field, index) => new FieldDefinition
            {
                Id = field.Id,
                BlockDefinitionId = Guid.Empty,
                Label = field.Label,
                FieldType = field.FieldType,
                DisplayOrder = index,
                OptionsJson = field.Definition.OptionsJson
            }).ToList()
        };
    }

    public IReadOnlyDictionary<Guid, string> CaptureDraftValues() => _isDraft
        ? AllFields.Where(field => !field.IsMeetings).ToDictionary(field => field.Id, field => field.SerializeValue())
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
        SelectedPageId = Guid.Empty;
        _pages.Clear();
        Blocks.Clear();
        StandaloneFields.Clear();
        _initialFieldValues.Clear();
        _draftValuesByField.Clear();
    }

    public Task RefreshMeetingsAsync(CancellationToken cancellationToken = default) =>
        RefreshMeetingsAsync(_externalEntityId, cancellationToken);

    private async Task RefreshMeetingsAsync(Guid contactId, CancellationToken cancellationToken)
    {
        var fields = AllFields.Where(field => field.IsMeetings).ToList();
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

    public string ValidateFieldValues()
    {
        foreach (var field in AllFields)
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

        // A structure-editing session for an existing contact is an in-memory draft,
        // but its record ID remains valid: field values may still auto-save without
        // committing the pending template structure. Only new-contact drafts have no record.
        if (_isDraft && _recordId == Guid.Empty)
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
            foreach (var field in AllFields)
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
                await _formService.SaveFieldValuesAsync(_recordId, pendingValues, cancellationToken);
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

    public async Task AddStandaloneFieldAsync(
        FieldType fieldType,
        string? label,
        CancellationToken cancellationToken = default)
    {
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Le modèle ne contient aucune page.");
        var fieldName = label?.Trim() ?? string.Empty;
        PushStructureUndo();
        FieldDefinition definition;
        if (_isDraft)
        {
            definition = new FieldDefinition
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = Guid.Empty,
                Label = fieldName,
                FieldType = fieldType,
                DisplayOrder = StandaloneFields.Count,
                OptionsJson = fieldType == FieldType.Dropdown
                    ? JsonSerializer.Serialize(new[] { "Option 1", "Option 2" })
                    : "[]"
            };
        }
        else
        {
            definition = await _formService.AddStandaloneFieldAsync(
                _templateId, SelectedPageId, fieldName, fieldType, cancellationToken);
            if (fieldType == FieldType.Dropdown)
            {
                definition.OptionsJson = JsonSerializer.Serialize(new[] { "Option 1", "Option 2" });
                await _formService.UpdateFieldAsync(definition, cancellationToken);
            }
        }

        var selectedPageIndex = _pages.FindIndex(page => page.Id == SelectedPageId);
        if (selectedPageIndex >= 0 && !_pages[selectedPageIndex].Items.Any(item => item.FieldId == definition.Id))
        {
            var selectedPage = _pages[selectedPageIndex];
            _pages[selectedPageIndex] = selectedPage with
            {
                Items = selectedPage.Items.Append(new DynamicFormTemplatePageItem(
                    "Field", null, definition.Id, selectedPage.Items.Count)).ToArray()
            };
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(DisplayBlocks));
        }

        StandaloneFields.Add(new DynamicRecordFieldItem(definition, null, _serializer)
        {
            MeetingsContactId = _externalEntityId,
            IsEditing = _isDraft
        });
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(DisplayBlocks));
        if (fieldType == FieldType.Meetings)
            await RefreshMeetingsAsync(_externalEntityId, cancellationToken);
        if (!_isDraft)
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task DeleteStandaloneFieldAsync(
        DynamicRecordFieldItem field,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            PushStructureUndo();
            StandaloneFields.Remove(field);
            _standaloneDisplayItems.Remove(field.Id);
            _pages = _pages.Select(page => page with
            {
                Items = page.Items.Where(item => item.FieldId != field.Id).ToArray()
            }).ToList();
            return;
        }

        await _formService.DeleteFieldAsync(field.Id, cancellationToken);
        StandaloneFields.Remove(field);
        _standaloneDisplayItems.Remove(field.Id);
        _pages = _pages.Select(page => page with
        {
            Items = page.Items.Where(item => item.FieldId != field.Id).ToArray()
        }).ToList();
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task AddFieldAsync(
        DynamicRecordBlockItem block,
        FieldType fieldType,
        string? label,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            PushStructureUndo();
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
                MeetingsContactId = _externalEntityId,
                IsEditing = true
            };
            block.Fields.Add(draftField);
            return;
        }

        var field = await _formService.AddFieldAsync(
            block.BlockDefinitionId,
            label?.Trim() ?? string.Empty,
            fieldType,
            cancellationToken);
        if (fieldType == FieldType.Dropdown)
        {
            field.OptionsJson = JsonSerializer.Serialize(new[] { "Option 1", "Option 2" });
            await _formService.UpdateFieldAsync(field, cancellationToken);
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
            PushStructureUndo();
            var draftBlock = new BlockDefinition
            {
                Id = Guid.NewGuid(),
                TemplateId = _templateId,
                Name = string.IsNullOrWhiteSpace(name) ? "Nouveau bloc" : name.Trim(),
                DisplayOrder = Blocks.Count
            };
            var draftItem = new DynamicRecordBlockItem(draftBlock.Id, draftBlock.Name, []);
            Blocks.Add(draftItem);
            var pageIndex = _pages.FindIndex(page => page.Id == SelectedPageId);
            if (pageIndex >= 0)
            {
                var page = _pages[pageIndex];
                _pages[pageIndex] = page with
                {
                    Items = page.Items.Append(new DynamicFormTemplatePageItem("Block", draftBlock.Id, null, page.Items.Count)).ToArray()
                };
                OnPropertyChanged(nameof(Pages));
                OnPropertyChanged(nameof(DisplayBlocks));
            }
            return draftItem;
        }

        var block = await _formService.AddBlockAsync(
            _templateId,
            string.IsNullOrWhiteSpace(name) ? "Nouveau bloc" : name.Trim(),
            cancellationToken);
        var item = new DynamicRecordBlockItem(block.Id, block.Name, []);
        Blocks.Add(item);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return item;
    }

    public Task SaveBackupAfterChangeAsync(CancellationToken cancellationToken = default) =>
        _automaticBackupService.SaveAfterChangeAsync(cancellationToken);

    public Task<IReadOnlyList<BlockTemplateDefinition>> GetBlockTemplatesAsync(
        CancellationToken cancellationToken = default) =>
        _formService.GetBlockTemplatesAsync(cancellationToken);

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

        if (_isDraft && !string.Equals(field.Definition.OptionsJson, JsonSerializer.Serialize(options), StringComparison.Ordinal))
            PushStructureUndo();
        field.SetOptions(options);
        if (!_isDraft)
        {
            await _formService.UpdateFieldAsync(field.Definition, cancellationToken);
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        }
    }

    public async Task<DynamicRecordBlockItem> AddBlockFromTemplateAsync(
        Guid blockTemplateId,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            PushStructureUndo();
            var source = await _formService.GetBlockTemplateAsync(blockTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle de bloc sélectionné est introuvable.");
            var block = new BlockDefinition
            {
                Id = Guid.NewGuid(),
                TemplateId = _templateId,
                Name = source.Template.BlockName,
                DisplayOrder = Blocks.Count
            };
            var fields = source.Fields.OrderBy(field => field.DisplayOrder).Select(field =>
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

        var model = await _formService.AddBlockFromTemplateAsync(_templateId, blockTemplateId, cancellationToken);
        var item = new DynamicRecordBlockItem(
            model.Block.Id,
            model.Block.Name,
            model.Fields.OrderBy(field => field.DisplayOrder)
                .Select(field => new DynamicRecordFieldItem(field, null, _serializer)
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
        var fields = block.Fields.Select(field => field.Definition).ToList();
        await _formService.SaveBlockTemplateAsync(name, block.Name, fields, cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveBlockAsync(
        DynamicRecordBlockItem block,
        int offset,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            PushStructureUndo();
            MoveLocalItem(Blocks, block, offset);
            return;
        }

        await _formService.MoveBlockAsync(_templateId, block.BlockDefinitionId, offset, cancellationToken);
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
            PushStructureUndo();
            Blocks.Remove(block);
            return;
        }

        await _formService.DeleteBlockAsync(block.BlockDefinitionId, cancellationToken);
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
            PushStructureUndo();
            block.Fields.Remove(field);
            return;
        }

        await _formService.DeleteFieldAsync(field.Id, cancellationToken);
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
            PushStructureUndo();
            MoveLocalItem(block.Fields, field, offset);
            return;
        }

        await _formService.MoveFieldAsync(block.BlockDefinitionId, field.Id, offset, cancellationToken);
        var index = block.Fields.IndexOf(field);
        var target = Math.Clamp(index + offset, 0, block.Fields.Count - 1);
        if (index != target)
        {
            block.Fields.RemoveAt(index);
            block.Fields.Insert(target, field);
        }

        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task MoveFieldToBlockAsync(
        DynamicRecordBlockItem sourceBlock,
        DynamicRecordBlockItem targetBlock,
        DynamicRecordFieldItem field,
        int targetIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(sourceBlock);
        ArgumentNullException.ThrowIfNull(targetBlock);
        ArgumentNullException.ThrowIfNull(field);
        if (sourceBlock.IsStandaloneGroup || targetBlock.IsStandaloneGroup || sourceBlock == targetBlock ||
            !sourceBlock.Fields.Contains(field))
            return;

        if (_isDraft)
            PushStructureUndo();
        if (!_isDraft)
            await _formService.MoveFieldToBlockAsync(
                sourceBlock.BlockDefinitionId,
                targetBlock.BlockDefinitionId,
                field.Id,
                targetIndex,
                cancellationToken);

        sourceBlock.Fields.Remove(field);
        field.Definition.BlockDefinitionId = targetBlock.BlockDefinitionId;
        targetBlock.Fields.Insert(Math.Clamp(targetIndex, 0, targetBlock.Fields.Count), field);

        for (var index = 0; index < sourceBlock.Fields.Count; index++)
            sourceBlock.Fields[index].Definition.DisplayOrder = index;
        for (var index = 0; index < targetBlock.Fields.Count; index++)
            targetBlock.Fields[index].Definition.DisplayOrder = index;

        if (!_isDraft)
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task CancelStructureDraftAsync(CancellationToken cancellationToken = default)
    {
        if (!_isDraft || _recordId == Guid.Empty)
            return;

        var record = await _formService.GetRecordAsync(_recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche d’origine est introuvable. Les modifications structurelles restent en mémoire et n’ont pas été abandonnées.");
        await LoadAsync(record, cancellationToken);
        _undoHistory.Clear();
        _redoHistory.Clear();
        NotifyStructureHistoryChanged();
        OnPropertyChanged(nameof(IsDraft));
    }

    public async Task SaveTemplateChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!_isDraft)
            return;

        var blocks = Blocks.Select((block, blockOrder) =>
            new DynamicFormTemplateBlock(
                block.BlockDefinitionId,
                block.Name.Trim(),
                blockOrder,
                block.Fields.Select((field, fieldOrder) =>
                    new DynamicFormTemplateField(
                        field.Id,
                        field.Label.Trim(),
                        field.FieldType,
                        fieldOrder,
                        field.Definition.OptionsJson)).ToArray()))
            .ToArray();
        var standaloneFields = StandaloneFields.Select((field, index) =>
            new DynamicFormTemplateField(
                field.Id,
                field.Label.Trim(),
                field.FieldType,
                index,
                field.Definition.OptionsJson))
            .ToArray();

        await _formService.ReplaceStructureAsync(
            _templateId, blocks, standaloneFields, _pages, cancellationToken);

        _isDraft = false;
        _undoHistory.Clear();
        _redoHistory.Clear();
        NotifyStructureHistoryChanged();
        OnPropertyChanged(nameof(IsDraft));
        foreach (var field in AllFields)
            field.IsEditing = false;
        await RefreshMeetingsAsync(cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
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
    public bool IsStandaloneGroup => BlockDefinitionId == Guid.Empty;
    public bool CanAddField => IsUnlocked && !IsStandaloneGroup;
    private bool isFieldPaletteVisible;
    public bool IsFieldPaletteVisible
    {
        get => isFieldPaletteVisible;
        set => SetProperty(ref isFieldPaletteVisible, value);
    }
    public bool IsStructureEditing { get; set; }
    private bool isReorderTarget;
    public bool IsReorderTarget
    {
        get => isReorderTarget;
        set => SetProperty(ref isReorderTarget, value);
    }
    private bool isFieldEndDropTarget;
    public bool IsFieldEndDropTarget
    {
        get => isFieldEndDropTarget;
        set => SetProperty(ref isFieldEndDropTarget, value);
    }
    public bool CanEditBlockStructure => IsStructureEditing && !IsStandaloneGroup;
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
}

public sealed class DynamicRecordFieldItem : ObservableObject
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
    private bool isBlockEditing;
    private bool isReorderTarget;
    private bool hasSavedValue;

    public bool IsReorderTarget
    {
        get => isReorderTarget;
        set => SetProperty(ref isReorderTarget, value);
    }

    public DynamicRecordFieldItem(FieldDefinition definition, FieldValue? savedValue, DynamicFieldValueSerializer serializer)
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
        FieldType.Meetings => HasMeetings ? $"{Meetings.Count} rendez-vous" : string.Empty,
        FieldType.Checkbox => hasSavedValue ? BooleanValue ? "Oui" : "Non" : string.Empty,
        FieldType.Date => hasSavedValue ? DateValue.ToString("d", CultureInfo.CurrentCulture) : string.Empty,
        _ => Value
    };
    public bool HasDisplayValue => !string.IsNullOrWhiteSpace(DisplayValue);
    // All populated values share the same read-only display; address editing keeps its dedicated inputs.
    public bool IsValueReadOnly => !IsMeetings && !IsDocument && !IsEditing;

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
        FieldType.Document => _serializer.Serialize(new DocumentValue { FilePath = DocumentPath, FileName = System.IO.Path.GetFileName(DocumentPath) }),
        FieldType.Meetings => string.Empty,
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

using System.Collections.ObjectModel;
using System.Diagnostics;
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
    IMeetingService? meetingService = null,
    IListRepository? listRepository = null,
    IDynamicFormRecordRepository? listRecordRepository = null,
    IListSynchronizationService? listSynchronizationService = null) : ObservableObject
{
    private readonly IClientDynamicRecordEditingService _formService = formService;
    private readonly DynamicFieldValueSerializer _serializer = serializer;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IAutomaticBackupService _automaticBackupService = automaticBackupService;
    private readonly IMeetingService? _meetingService = meetingService;
    private readonly IListRepository? _listRepository = listRepository;
    private readonly IDynamicFormRecordRepository? _listRecordRepository = listRecordRepository;
    private readonly IListSynchronizationService? _listSynchronizationService = listSynchronizationService;
    private Guid _recordId;
    private Guid _templateId;
    private Guid _externalEntityId;
    private readonly object _meetingsRefreshSync = new();
    private CancellationTokenSource? _meetingsRefreshCts;
    private long _meetingsRefreshVersion;
    private readonly object _loadRequestSync = new();
    private CancellationTokenSource? _loadRequestCts;
    private long _loadRequestVersion;
    private bool _isDraft;
    private bool _structureOnlyExternalDraft;
    private List<DynamicFormTemplatePage> _pages = [];
    private readonly Dictionary<Guid, string> _initialFieldValues = [];
    private readonly Dictionary<Guid, DynamicRecordBlockItem> _standaloneDisplayItems = [];
    private readonly Dictionary<string, DynamicRecordBlockItem> _listDisplayItems = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<Guid, string> _draftValuesByField = [];
    private sealed record StructureSnapshot(
        TemplateDefinition Template,
        DynamicRecordStructureSnapshotData Data);

    private readonly BoundedUndoRedoHistory<StructureSnapshot> _structureHistory = new(50);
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

    /// <summary>All-or-nothing draft change: one Undo step on success, previous draft restored on failure.</summary>
    public async Task RunStructureTransactionAsync(Func<Task> mutation)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        if (!_isDraft || _structureChangeDepth > 0)
        {
            await mutation();
            return;
        }

        var before = CreateStructureSnapshot();
        _structureChangeDepth++;
        try
        {
            await mutation();
        }
        catch
        {
            RestoreStructureSnapshot(before);
            throw;
        }
        finally
        {
            _structureChangeDepth--;
        }

        _structureHistory.Push(before);
        NotifyStructureHistoryChanged();
    }

    // A menu action rewrites the template: it must belong to this record only.
    private async Task EnsurePrivateStructureAsync(CancellationToken cancellationToken)
    {
        var template = _recordId == Guid.Empty || _externalEntityId == Guid.Empty
            ? null
            : await _formService.GetTemplateAsync(_templateId, cancellationToken);
        if (template?.Template.OwnerEntityId != _externalEntityId)
            throw new InvalidOperationException("La structure de cette fiche est partagée ou non enregistrée : elle ne peut pas être modifiée directement.");
    }

    /// <summary>Applies one structural action and writes it atomically; a failure restores the previous structure and adds no Undo step.</summary>
    public async Task ApplyStructureActionAsync(Func<Task> mutation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mutation);
        if (!_isDraft)
            throw new InvalidOperationException("La structure de la fiche n’est pas chargée.");

        await EnsurePrivateStructureAsync(cancellationToken);
        await RunStructureTransactionAsync(async () =>
        {
            await mutation();
            await WriteStructureAsync(cancellationToken);
        });
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    public async Task<bool> UndoStructureActionAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePrivateStructureAsync(cancellationToken);
        if (!UndoStructure()) return false;
        try { await WriteStructureAsync(cancellationToken); }
        catch { RedoStructure(); throw; }
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RedoStructureActionAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePrivateStructureAsync(cancellationToken);
        if (!RedoStructure()) return false;
        try { await WriteStructureAsync(cancellationToken); }
        catch { UndoStructure(); throw; }
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return true;
    }

    public Action<string>? DiagnosticSink { get; set; }

    public bool CanUndoStructure => _isDraft && _structureHistory.CanUndo;
    public bool CanRedoStructure => _isDraft && _structureHistory.CanRedo;

    private void NotifyStructureHistoryChanged()
    {
        OnPropertyChanged(nameof(CanUndoStructure));
        OnPropertyChanged(nameof(CanRedoStructure));
        StructureHistoryChanged?.Invoke(this, EventArgs.Empty);
    }

    private StructureSnapshot CreateStructureSnapshot()
    {
        var template = CaptureDraftTemplate(TemplateName);
        var structure = DynamicRecordStructureSnapshotCaptureOperations.CreatePlan(
            template.Blocks.Select(block => new DynamicRecordSnapshotCaptureBlock(
                block.Block.Id, block.Block.Name, block.Block.DisplayOrder,
                block.Fields.Select(field => new DynamicRecordSnapshotCaptureField(
                    field.Id, field.BlockDefinitionId, field.Label, field.FieldType.ToString(),
                    field.DisplayOrder, field.OptionsJson)).ToArray())),
            template.StandaloneFields.Select(field => new DynamicRecordSnapshotCaptureField(
                field.Id, Guid.Empty, field.Label, field.FieldType.ToString(),
                field.DisplayOrder, field.OptionsJson)));

        var data = DynamicRecordStructureSnapshotCaptureOperations.CreateSnapshotData(
            structure, CaptureDraftValues(),
            Blocks.Where(block => block.IsUnlocked).Select(block => block.BlockDefinitionId),
            template.Pages.Select(page => page.Id), SelectedPageId);
        return new StructureSnapshot(template, data);
    }

    private void PushStructureUndo()
    {
        if (!_isDraft || _structureChangeDepth > 0) return;
        _structureHistory.Push(CreateStructureSnapshot());
        NotifyStructureHistoryChanged();
    }

    public bool UndoStructure()
    {
        if (!CanUndoStructure ||
            !_structureHistory.TryUndo(CreateStructureSnapshot(), out var snapshot))
            return false;
        RestoreStructureSnapshot(snapshot);
        NotifyStructureHistoryChanged();
        return true;
    }

    public bool RedoStructure()
    {
        if (!CanRedoStructure ||
            !_structureHistory.TryRedo(CreateStructureSnapshot(), out var snapshot))
            return false;
        RestoreStructureSnapshot(snapshot);
        NotifyStructureHistoryChanged();
        return true;
    }

    private void RestoreStructureSnapshot(StructureSnapshot snapshot)
    {
        var plan = DynamicRecordStructureRestoreMapper.Create(snapshot.Template, snapshot.Data);

        TemplateName = snapshot.Template.Template.Name;
        _templateId = snapshot.Template.Template.Id;
        _pages = snapshot.Template.Pages.OrderBy(page => page.DisplayOrder).ToList();
        Blocks.Clear();
        StandaloneFields.Clear();
        _standaloneDisplayItems.Clear();
        _listDisplayItems.Clear();

        foreach (var block in plan.Blocks)
        {
            var fields = block.Fields.Select(fieldPlan =>
            {
                var item = new DynamicRecordFieldItem(fieldPlan.Definition, null, _serializer)
                {
                    MeetingsContactId = _externalEntityId
                };
                item.RestoreSerializedValue(fieldPlan.SerializedValue);
                item.IsEditing = false;
                return item;
            }).ToList();
            Blocks.Add(new DynamicRecordBlockItem(block.Id, block.Name, fields)
            {
                IsUnlocked = block.IsUnlocked
            });
        }

        foreach (var fieldPlan in plan.StandaloneFields)
        {
            var item = new DynamicRecordFieldItem(fieldPlan.Definition, null, _serializer)
            {
                MeetingsContactId = _externalEntityId
            };
            item.RestoreSerializedValue(fieldPlan.SerializedValue);
            item.IsEditing = false;
            StandaloneFields.Add(item);
        }

        SelectedPageId = plan.SelectedPageId;
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
        if (!_structureOnlyExternalDraft)
            _ = RefreshMeetingsAsync();
    }
    public ObservableCollection<DynamicRecordBlockItem> Blocks { get; } = [];

    public ObservableCollection<DynamicRecordFieldItem> StandaloneFields { get; } = [];

    private IEnumerable<DynamicRecordFieldItem> AllFields => Blocks.SelectMany(block => block.Fields).Concat(StandaloneFields);

    public IReadOnlyList<DynamicRecordBlockItem> DisplayBlocks
    {
        get
        {
            var blocksById = Blocks.ToDictionary(block => block.BlockDefinitionId);
            var fieldsById = StandaloneFields.ToDictionary(standaloneFieldItem => standaloneFieldItem.Id);
            var visibleItems = DynamicFormPageDisplayOperations.Resolve(
                _pages,
                SelectedPageId,
                blocksById.Keys,
                fieldsById.Keys);

            var result = new List<DynamicRecordBlockItem>(visibleItems.Count);
            foreach (var item in visibleItems)
            {
                if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                    blocksById.TryGetValue(item.DefinitionId, out var block))
                {
                    result.Add(block);
                }
                else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                         fieldsById.TryGetValue(item.DefinitionId, out var standaloneFieldItem))
                {
                    result.Add(GetStandaloneDisplayItem(standaloneFieldItem));
                }
                else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(item.ObjectKey, "agenda-widget", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(GetListDisplayItem("agenda-widget", "Agenda"));
                }
                else if (string.Equals(item.Type, "List", StringComparison.OrdinalIgnoreCase) &&
                         string.Equals(item.ObjectKey, "agenda", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(GetListDisplayItem("agenda", "Historique agenda"));
                }
            }

            return result;
        }
    }

    private DynamicRecordBlockItem GetListDisplayItem(string listKey, string title)
    {
        if (!_listDisplayItems.TryGetValue(listKey, out var item))
        {
            item = DynamicRecordBlockItem.ForList(listKey, title);
            _listDisplayItems[listKey] = item;
        }
        else if (!string.Equals(item.Name, title, StringComparison.Ordinal))
        {
            item.Name = title;
        }

        return item;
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
        var pageState = DynamicFormPageSelectionOperations.Normalize(pages, selectedPageId);
        _pages = pageState.Pages.ToList();
        SelectedPageId = pageState.SelectedPageId;
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
    }

    public void SelectPage(Guid pageId)
    {
        if (_pages.All(page => page.Id != pageId) || SelectedPageId == pageId)
            return;
        SelectedPageId = pageId;
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
        if (!_structureOnlyExternalDraft)
            _ = RefreshMeetingsAsync();
    }

    public string TemplateName { get; private set; } = string.Empty;

    public Guid TemplateId => _templateId;

    public Guid RecordId => _recordId;

    public bool IsDraft => _isDraft;

    public Guid SelectedPageId { get; private set; }

    public IReadOnlyList<DynamicFormTemplatePage> Pages => _pages;

    public bool IsBusy { get; private set; }

    public IReadOnlyDictionary<Guid, string> CaptureFieldValues() =>
        DynamicRecordDraftValueOperations.Capture(AllFields.Select(field =>
            new DynamicRecordDraftFieldValue(field.Id, field.IsMeetings || field.IsAgendaHistory,
                field.IsMeetings || field.IsAgendaHistory ? string.Empty : field.SerializeValue())));

    public void BeginEditing() => ApplyEditingSession(null);

    public void BeginEditing(DynamicRecordFieldItem selectedField)
    {
        ArgumentNullException.ThrowIfNull(selectedField);
        if (!AllFields.Contains(selectedField))
            throw new InvalidOperationException("Ce champ n'appartient pas à la fiche actuellement ouverte.");

        ApplyEditingSession(selectedField.Id);
    }

    private void ApplyEditingSession(Guid? selectedFieldId)
    {
        var session = DynamicRecordEditingSessionOperations.Create(
            AllFields.Select(field => new DynamicRecordEditingField(
                field.Id, field.IsMeetings || field.IsAgendaHistory, field.SerializeValue())),
            selectedFieldId);
        _initialFieldValues.Clear();
        foreach (var pair in session.InitialValues)
            _initialFieldValues.Add(pair.Key, pair.Value);
        foreach (var field in AllFields)
            field.IsEditing = session.EditableFieldIds.Contains(field.Id);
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
        foreach (var field in AllFields.Where(field => !field.IsMeetings && !field.IsAgendaHistory))
            _initialFieldValues[field.Id] = field.SerializeValue();
    }

    private async Task RefreshListDropdownsAsync(CancellationToken cancellationToken)
    {
        if (_listRepository is null || _listRecordRepository is null)
            return;

        // Multiple dropdown fields often reference the same list. Resolve and
        // synchronize each list once, load its links once, and reuse each linked
        // record across all dropdowns during this refresh.
        var resolvedLists = new Dictionary<Guid, ListDefinition?>();
        var linksByListId = new Dictionary<Guid, IReadOnlyList<ListRecordSourceLink>>();
        var recordsById = new Dictionary<Guid, DynamicFormRecord?>();
        var synchronizedListIds = new HashSet<Guid>();

        foreach (var field in AllFields.Where(field => field.IsDropdown && field.IsListBackedDropdown))
        {
            var configuration = field.ListDropdownConfiguration;
            if (configuration is null)
                continue;

            var configurationKey = configuration.ListTemplateId != Guid.Empty
                ? configuration.ListTemplateId
                : configuration.ListDefinitionId;
            var listTimer = Stopwatch.StartNew();
            var synchronizationElapsedMs = 0L;
            var linksElapsedMs = 0L;
            var recordsElapsedMs = 0L;
            if (!resolvedLists.TryGetValue(configurationKey, out var list))
            {
                list = await ResolveDropdownListAsync(configuration, cancellationToken);
                resolvedLists[configurationKey] = list;
            }

            if (list is null || !list.IsEnabled)
            {
                field.SetListDropdownOptions([]);
                continue;
            }

            if (synchronizedListIds.Add(list.Id) &&
                _listSynchronizationService is not null &&
                !string.IsNullOrWhiteSpace(list.DataSourceKey))
            {
                var syncTimer = Stopwatch.StartNew();
                var syncResult = await _listSynchronizationService.SynchronizeAsync(
                    list.Id, _externalEntityId, "Client", cancellationToken);
                if (syncResult.CreatedRecords > 0 || syncResult.UpdatedRecords > 0 ||
                    syncResult.MarkedOutOfCriteria > 0)
                    await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
                synchronizationElapsedMs = syncTimer.ElapsedMilliseconds;
            }

            if (!linksByListId.TryGetValue(list.Id, out var links))
            {
                var linksTimer = Stopwatch.StartNew();
                links = await _listRepository.GetSourceLinksAsync(list.Id, cancellationToken);
                linksElapsedMs = linksTimer.ElapsedMilliseconds;
                linksByListId[list.Id] = links;
            }

            var options = new List<DropdownListOption>();
            var recordsTimer = Stopwatch.StartNew();
            var eligibleRecordIds = links
                .Where(link => link.IsInCriteria && !link.SourceMissing)
                .Select(link => link.EntityRecordId)
                .Where(recordId => !recordsById.ContainsKey(recordId))
                .Distinct()
                .ToArray();

            if (eligibleRecordIds.Length > 0)
            {
                var loadedRecords = await _listRecordRepository.GetRecordsAsync(
                    eligibleRecordIds, cancellationToken);
                foreach (var loadedRecord in loadedRecords)
                    recordsById[loadedRecord.Id] = loadedRecord;
                foreach (var missingId in eligibleRecordIds.Where(recordId => !recordsById.ContainsKey(recordId)))
                    recordsById[missingId] = null;
            }

            foreach (var link in links.Where(link => link.IsInCriteria && !link.SourceMissing))
            {
                if (!recordsById.TryGetValue(link.EntityRecordId, out var record) ||
                    record is null || record.TemplateId != list.RecordTemplateId)
                    continue;

                var value = record.Blocks.SelectMany(block => block.Values)
                    .Concat((record.StandaloneFields ?? [])
                        .Where(item => item.Value is not null)
                        .Select(item => item.Value!))
                    .FirstOrDefault(item => item.FieldDefinitionId == configuration.LabelFieldDefinitionId);
                if (value is null)
                    continue;

                var label = _serializer.DeserializeTextValue(value.ValueJson);
                if (!string.IsNullOrWhiteSpace(label))
                    options.Add(new DropdownListOption(record.Id.ToString("D"), label));
            }

            recordsElapsedMs = recordsTimer.ElapsedMilliseconds;
            field.SetListDropdownOptions(options
                .GroupBy(option => option.Value, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .OrderBy(option => option.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToArray());
            DiagnosticSink?.Invoke(
                $"ClientDynamicRecord.ListDropdown.Completed; ListId={list.Id}; TotalElapsedMs={listTimer.ElapsedMilliseconds}; SynchronizationElapsedMs={synchronizationElapsedMs}; LinksElapsedMs={linksElapsedMs}; RecordsElapsedMs={recordsElapsedMs}; Links={links.Count}; Options={options.Count}");
        }
    }

    private async Task<ListDefinition?> ResolveDropdownListAsync(
        ListDropdownOptions configuration,
        CancellationToken cancellationToken)
    {
        if (_listRepository is null)
            return null;

        if (configuration.ListTemplateId == Guid.Empty)
            return await _listRepository.GetByIdAsync(configuration.ListDefinitionId, cancellationToken);

        if (_externalEntityId == Guid.Empty)
            return null;

        var template = await _listRepository.GetTemplateAsync(configuration.ListTemplateId, cancellationToken);
        if (template is null)
            return null;

        var criteriaOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var criteria = string.Equals(template.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase)
            ? (JsonSerializer.Deserialize<AgendaListCriteria>(template.CriteriaJson, criteriaOptions) ?? new AgendaListCriteria())
                with { ContactId = _externalEntityId }
            : null;
        if (criteria is null)
            return null;

        var criteriaJson = JsonSerializer.Serialize(criteria, criteriaOptions);
        var existing = (await _listRepository.GetAllAsync(cancellationToken))
            .FirstOrDefault(list =>
                list.SavedTemplateId == template.Id &&
                string.Equals(list.DataSourceKey, template.DataSourceKey, StringComparison.OrdinalIgnoreCase) &&
                HasContactContext(list.CriteriaJson, _externalEntityId));

        if (existing is not null && existing.RecordTemplateId == template.RecordTemplateId)
        {
            // Opening a contact must not rewrite an unchanged derived list. Apart
            // from unnecessary SQLite writes, changing UpdatedAt on every read
            // creates avoidable backup and synchronization churn.
            var unchanged =
                string.Equals(existing.Name, template.Name, StringComparison.Ordinal) &&
                string.Equals(existing.Description, template.Description, StringComparison.Ordinal) &&
                string.Equals(existing.CriteriaJson, criteriaJson, StringComparison.Ordinal) &&
                string.Equals(existing.DisplayDefinitionJson, template.DisplayDefinitionJson, StringComparison.Ordinal) &&
                string.Equals(existing.FieldMappingsJson, template.FieldMappingsJson, StringComparison.Ordinal) &&
                existing.IsEnabled;

            if (unchanged)
                return existing;

            return await _listRepository.SaveAsync(existing with
            {
                Name = template.Name,
                Description = template.Description,
                CriteriaJson = criteriaJson,
                DisplayDefinitionJson = template.DisplayDefinitionJson,
                FieldMappingsJson = template.FieldMappingsJson,
                IsEnabled = true,
                UpdatedAt = DateTime.UtcNow
            }, cancellationToken);
        }

        var now = DateTime.UtcNow;
        var created = await _listRepository.SaveAsync(new ListDefinition(
            Guid.NewGuid(),
            template.WorkspaceId,
            template.Name,
            template.Description,
            template.DataSourceKey,
            criteriaJson,
            template.RecordTemplateId,
            template.DisplayDefinitionJson,
            template.Id,
            true,
            now,
            now,
            template.FieldMappingsJson), cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        return created;
    }

    private static bool HasContactContext(string criteriaJson, Guid contactId)
    {
        try
        {
            return JsonSerializer.Deserialize<AgendaListCriteria>(
                criteriaJson, new JsonSerializerOptions(JsonSerializerDefaults.Web))?.ContactId == contactId;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public async Task LoadAsync(Guid clientId, Guid templateId, CancellationToken cancellationToken = default)
    {
        var request = BeginLoadRequest(cancellationToken);
        try
        {
            var record = await _formService.GetOrCreateRecordAsync(clientId, templateId, request.Token);
            var template = await _formService.GetTemplateAsync(record.Record.TemplateId, request.Token)
                ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
            await LoadCoreAsync(record, template, request.Version, request.Token, loadRelatedData: true);
        }
        catch (OperationCanceledException) when (request.Version != Volatile.Read(ref _loadRequestVersion))
        {
            // A newer load superseded this request; this is not a user-visible failure.
        }
        finally
        {
            EndLoadRequest(request);
        }
    }

    public async Task LoadAsync(EntityRecordModel record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        var request = BeginLoadRequest(cancellationToken);
        try
        {
            var template = await _formService.GetTemplateAsync(record.Record.TemplateId, request.Token)
                ?? throw new InvalidOperationException("Le modèle demandé n’existe pas.");
            await LoadCoreAsync(record, template, request.Version, request.Token, loadRelatedData: true);
        }
        catch (OperationCanceledException) when (request.Version != Volatile.Read(ref _loadRequestVersion))
        {
            // A newer load superseded this request; this is not a user-visible failure.
        }
        finally
        {
            EndLoadRequest(request);
        }
    }

    public async Task LoadAsync(
        EntityRecordModel record,
        TemplateDefinition template,
        CancellationToken cancellationToken = default,
        bool loadRelatedData = true)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(template);
        var request = BeginLoadRequest(cancellationToken);
        try
        {
            await LoadCoreAsync(record, template, request.Version, request.Token, loadRelatedData);
        }
        catch (OperationCanceledException) when (request.Version != Volatile.Read(ref _loadRequestVersion))
        {
            // A newer load superseded this request; this is not a user-visible failure.
        }
        finally
        {
            EndLoadRequest(request);
        }
    }

    private (long Version, CancellationToken Token, CancellationTokenSource Source) BeginLoadRequest(
        CancellationToken cancellationToken)
    {
        lock (_loadRequestSync)
        {
            _loadRequestCts?.Cancel();
            var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _loadRequestCts = source;
            return (++_loadRequestVersion, source.Token, source);
        }
    }

    private void EndLoadRequest((long Version, CancellationToken Token, CancellationTokenSource Source) request)
    {
        lock (_loadRequestSync)
        {
            if (request.Version == _loadRequestVersion &&
                ReferenceEquals(_loadRequestCts, request.Source))
                _loadRequestCts = null;
            request.Source.Dispose();
        }
    }

    private async Task LoadCoreAsync(
        EntityRecordModel record,
        TemplateDefinition template,
        long requestVersion,
        CancellationToken cancellationToken,
        bool loadRelatedData)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (requestVersion != Volatile.Read(ref _loadRequestVersion))
            return;
        if (loadRelatedData)
            _structureOnlyExternalDraft = false;
        if (record.Record.TemplateId != template.Template.Id)
            throw new InvalidOperationException("Le modèle fourni ne correspond pas à la fiche.");
        IsBusy = true;
        OnPropertyChanged(nameof(IsBusy));
        var loadTimer = Stopwatch.StartNew();
        var stageTimer = Stopwatch.StartNew();
        try
        {
            _recordId = record.Record.Id;
            _externalEntityId = record.Record.ExternalEntityId;
            _isDraft = false;
            _templateId = template.Template.Id;
            _pages = template.Pages.OrderBy(page => page.DisplayOrder).ToList();
            _pages = DynamicFormPageLayoutOperations.EnsureAllDefinitionsPlaced(
                _pages,
                template.Blocks.Select(block => block.Block.Id),
                template.StandaloneFields.Select(field => field.Id),
                Guid.NewGuid()).ToList();
            DiagnosticSink?.Invoke(
                $"ClientDynamicRecord.Load.LayoutCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; Pages={_pages.Count}; Blocks={template.Blocks.Count}; StandaloneFields={template.StandaloneFields.Count}");
            stageTimer.Restart();
            SelectedPageId = _pages.FirstOrDefault()?.Id ?? Guid.Empty;
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            StandaloneFields.Clear();
            _standaloneDisplayItems.Clear();
            _listDisplayItems.Clear();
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

            // Notify only after the backing collections are fully materialized.
            // This avoids refreshing the UI against stale/empty collections.
            OnPropertyChanged(nameof(DisplayBlocks));
            DiagnosticSink?.Invoke(
                $"ClientDynamicRecord.Load.MaterializationCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}; Blocks={Blocks.Count}; Fields={Blocks.Sum(block => block.Fields.Count)}; StandaloneFields={StandaloneFields.Count}");
            if (loadRelatedData)
            {
                stageTimer.Restart();
                await RefreshMeetingsAsync(record.Record.ExternalEntityId, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (requestVersion != Volatile.Read(ref _loadRequestVersion))
                    return;
                DiagnosticSink?.Invoke(
                    $"ClientDynamicRecord.Load.MeetingsCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}");
                stageTimer.Restart();
                await RefreshListDropdownsAsync(cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                if (requestVersion != Volatile.Read(ref _loadRequestVersion))
                    return;
                DiagnosticSink?.Invoke(
                    $"ClientDynamicRecord.Load.ListsCompleted; ElapsedMs={stageTimer.ElapsedMilliseconds}");
            }
            else
            {
                DiagnosticSink?.Invoke("ClientDynamicRecord.Load.RelatedDataSkipped; StructureEditor=true");
            }
            DiagnosticSink?.Invoke(
                $"ClientDynamicRecord.Load.Completed; TotalElapsedMs={loadTimer.ElapsedMilliseconds}; Blocks={Blocks.Count}; Fields={Blocks.Sum(block => block.Fields.Count)}; StandaloneFields={StandaloneFields.Count}");
        }
        finally
        {
            if (requestVersion == Volatile.Read(ref _loadRequestVersion))
            {
                IsBusy = false;
                OnPropertyChanged(nameof(IsBusy));
            }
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
        _structureOnlyExternalDraft = true;
        await LoadAsync(record, template, cancellationToken, loadRelatedData: false);
        // LoadAsync may have been superseded by navigation to another record.
        // Never turn that newer record into a structure draft by accident.
        if (_recordId != record.Record.Id || _templateId != template.Template.Id)
            return;
        _isDraft = true;
        _structureHistory.Clear();
        NotifyStructureHistoryChanged();
        foreach (var field in AllFields)
            field.IsEditing = false;
        OnPropertyChanged(nameof(IsDraft));
    }

    public async Task LoadDraftAsync(TemplateDefinition template, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(template);
        var request = BeginLoadRequest(cancellationToken);
        try
        {
            request.Token.ThrowIfCancellationRequested();
            if (request.Version != Volatile.Read(ref _loadRequestVersion))
                return;
            _structureOnlyExternalDraft = false;
            IsBusy = true;
            OnPropertyChanged(nameof(IsBusy));
            _structureHistory.Clear();
            NotifyStructureHistoryChanged();
            if (_isDraft)
            {
                var currentValues = AllFields.Select(field =>
                    new DraftFieldValue(field.Id, field.SerializeValue()));
                DraftFieldValueTransferOperations.MergeUniqueValues(_draftValuesByField, currentValues);
            }

            _recordId = Guid.Empty;
            _externalEntityId = Guid.Empty;
            _isDraft = true;
            _templateId = template.Template.Id;
            _pages = DynamicRecordDraftLayoutOperations.CreateInitialPages(
                template.Pages,
                template.Blocks.Select(block => block.Block.Id),
                template.StandaloneFields.Select(field => field.Id)).ToList();
            SelectedPageId = _pages[0].Id;
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            TemplateName = template.Template.Name;
            OnPropertyChanged(nameof(TemplateName));
            Blocks.Clear();
            StandaloneFields.Clear();
            _standaloneDisplayItems.Clear();
            _listDisplayItems.Clear();
            _initialFieldValues.Clear();
            var targetFieldIds = DraftFieldValueTransferOperations.GetUniqueTargetIds(
                template.Blocks.SelectMany(block => block.Fields)
                    .Concat(template.StandaloneFields)
                    .Select(field => field.Id));
            foreach (var block in template.Blocks.OrderBy(item => item.Block.DisplayOrder))
            {
                var fieldDefinitions = block.Fields.OrderBy(field => field.DisplayOrder).ToList();
                var blockItem = new DynamicRecordBlockItem(
                    block.Block.Id,
                    block.Block.Name,
                    fieldDefinitions.Select(field =>
                    {
                        var savedValue = targetFieldIds.Contains(field.Id) &&
                                         _draftValuesByField.TryGetValue(field.Id, out var valueJson)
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
                var savedValue = targetFieldIds.Contains(definition.Id) &&
                                 _draftValuesByField.TryGetValue(definition.Id, out var valueJson)
                    ? new FieldValue { ValueJson = valueJson }
                    : null;
                var field = new DynamicRecordFieldItem(definition, savedValue, _serializer)
                {
                    IsEditing = true
                };
                StandaloneFields.Add(field);
                _initialFieldValues[field.Id] = field.SerializeValue();
            }

            // Notify only after the draft collections are fully materialized.
            OnPropertyChanged(nameof(DisplayBlocks));
            await RefreshListDropdownsAsync(request.Token);
            request.Token.ThrowIfCancellationRequested();
            if (request.Version != Volatile.Read(ref _loadRequestVersion))
                return;
        }
        catch (OperationCanceledException) when (request.Version != Volatile.Read(ref _loadRequestVersion))
        {
            // A newer record or draft load superseded this request.
        }
        finally
        {
            if (request.Version == Volatile.Read(ref _loadRequestVersion))
            {
                IsBusy = false;
                OnPropertyChanged(nameof(IsBusy));
            }
            EndLoadRequest(request);
        }
    }

    public TemplateDefinition CaptureDraftTemplate(string name, string entityType = "Client")
    {
        if (!_isDraft)
        {
            throw new InvalidOperationException("La fiche affichée n’est pas un brouillon.");
        }

        var plan = DynamicRecordStructureSnapshotCaptureOperations.CreatePlan(
            Blocks.Select((block, blockOrder) => new DynamicRecordSnapshotCaptureBlock(
                block.BlockDefinitionId, block.Name, blockOrder,
                block.Fields.Select((field, fieldOrder) => new DynamicRecordSnapshotCaptureField(
                    field.Id, block.BlockDefinitionId, field.Label, field.FieldType.ToString(),
                    fieldOrder, field.Definition.OptionsJson)).ToArray())),
            StandaloneFields.Select((field, index) => new DynamicRecordSnapshotCaptureField(
                field.Id, Guid.Empty, field.Label, field.FieldType.ToString(),
                index, field.Definition.OptionsJson)));

        return DynamicRecordDraftTemplateMapper.Create(
            _templateId, name, entityType, _pages, plan);
    }

    public IReadOnlyDictionary<Guid, string> CaptureDraftValues() => _isDraft
        ? DynamicRecordDraftValueOperations.Capture(AllFields.Select(field =>
            new DynamicRecordDraftFieldValue(field.Id, field.IsMeetings || field.IsAgendaHistory,
                field.IsMeetings || field.IsAgendaHistory ? string.Empty : field.SerializeValue())))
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
        TemplateName = string.Empty;
        SelectedPageId = Guid.Empty;
        _pages.Clear();
        Blocks.Clear();
        StandaloneFields.Clear();
        _standaloneDisplayItems.Clear();
        _listDisplayItems.Clear();
        _initialFieldValues.Clear();
        _draftValuesByField.Clear();
        _structureHistory.Clear();
        _structureChangeDepth = 0;

        OnPropertyChanged(nameof(IsDraft));
        OnPropertyChanged(nameof(TemplateName));
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(DisplayBlocks));
        NotifyStructureHistoryChanged();
    }

    public Task RefreshMeetingsAsync(CancellationToken cancellationToken = default) =>
        RefreshMeetingsAsync(_externalEntityId, cancellationToken);

    private async Task RefreshMeetingsAsync(Guid contactId, CancellationToken cancellationToken)
    {
        CancellationTokenSource refreshCts;
        long refreshVersion;
        lock (_meetingsRefreshSync)
        {
            refreshVersion = ++_meetingsRefreshVersion;
            _meetingsRefreshCts?.Cancel();
            refreshCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _meetingsRefreshCts = refreshCts;
        }

        try
        {
            var fields = AllFields.Where(field => field.IsMeetings).ToList();
            var listObjects = DisplayBlocks.Where(item => item.IsAgendaWidget || item.IsAgendaHistoryList).ToList();
            if (fields.Count == 0 && listObjects.Count == 0) return;

            IReadOnlyList<Meeting> meetings = _meetingService is null || contactId == Guid.Empty
                ? []
                : await _meetingService.GetForContactAsync(contactId, refreshCts.Token);
            if (refreshVersion != Volatile.Read(ref _meetingsRefreshVersion) ||
                contactId != _externalEntityId)
                return;

            foreach (var field in fields)
            {
                field.MeetingsContactId = contactId;
                field.Meetings.Clear();
                foreach (var meeting in meetings.OrderBy(item => item.StartAt))
                    field.Meetings.Add(meeting);
                field.OnMeetingsChanged();
            }
            foreach (var listObject in listObjects)
            {
                listObject.Meetings.Clear();
                // Agenda shows all appointments linked to this contact, not only future ones.
                // The dedicated history list presents the same records in reverse order.
                var orderedMeetings = listObject.IsAgendaHistoryList
                    ? meetings.OrderByDescending(item => item.StartAt)
                    : meetings.OrderBy(item => item.StartAt);
                foreach (var meeting in orderedMeetings)
                    listObject.Meetings.Add(meeting);
                listObject.OnMeetingsChanged();
            }
        }
        catch (OperationCanceledException) when (refreshCts.IsCancellationRequested)
        {
            // A newer contact/page request superseded this refresh.
        }
        catch (Exception exception)
        {
            DiagnosticSink?.Invoke($"ClientDynamicRecord.Meetings.RefreshFailed; {exception.GetType().Name}: {exception.Message}");
        }
        finally
        {
            lock (_meetingsRefreshSync)
            {
                if (refreshVersion == _meetingsRefreshVersion &&
                    ReferenceEquals(_meetingsRefreshCts, refreshCts))
                    _meetingsRefreshCts = null;
            }
            refreshCts.Dispose();
        }
    }

    public string ValidateFieldValues() =>
        DynamicFieldValueValidationOperations.Validate(AllFields.Select(field =>
            new DynamicFieldValidationInput(
                field.FieldType,
                field.Label,
                field.Value,
                field.IsListBackedDropdown
                    ? field.DropdownItems.Select(option => option.Value).ToArray()
                    : field.Options)));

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
                if (field.IsMeetings || field.IsAgendaHistory) continue;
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
            IsEditing = _isDraft && fieldType is not (FieldType.Meetings or FieldType.AgendaHistory)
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
            _pages = DynamicFormPageLayoutOperations.RemoveStandaloneFieldReference(_pages, field.Id).ToList();
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(DisplayBlocks));
            return;
        }

        await _formService.DeleteFieldAsync(field.Id, cancellationToken);
        StandaloneFields.Remove(field);
        _standaloneDisplayItems.Remove(field.Id);
        _pages = DynamicFormPageLayoutOperations.RemoveStandaloneFieldReference(_pages, field.Id).ToList();
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(DisplayBlocks));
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
                IsEditing = fieldType is not (FieldType.Meetings or FieldType.AgendaHistory)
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
                Name = name?.Trim() ?? string.Empty,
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
            name?.Trim() ?? string.Empty,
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
            var clonedBlock = DynamicRecordBlockTemplateOperations.CreateDraftBlock(
                source, _templateId, Blocks.Count);
            var fields = clonedBlock.Fields.Select(definition =>
                new DynamicRecordFieldItem(definition, null, _serializer)
                {
                    MeetingsContactId = _externalEntityId
                }).ToList();
            var draftItem = new DynamicRecordBlockItem(
                clonedBlock.Block.Id, clonedBlock.Block.Name, fields);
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

    public async Task<DynamicRecordFieldItem> CopyFieldAsync(
        DynamicRecordBlockItem block,
        DynamicRecordFieldItem source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isDraft)
            throw new InvalidOperationException("La copie doit être effectuée dans une transaction de structure.");
        if (!Blocks.Contains(block) || block.IsStandaloneGroup || block.IsSystemRequired || block.IsAgendaWidget || block.IsAgendaHistoryList ||
            source.IsStructureProtected || source.IsMeetings || source.IsAgendaHistory ||
            !block.Fields.Contains(source))
            throw new InvalidOperationException("Ce champ ne peut pas être copié.");

        var definition = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = block.BlockDefinitionId,
            Label = source.Label,
            FieldType = source.FieldType,
            DisplayOrder = block.Fields.Count,
            OptionsJson = source.Definition.OptionsJson
        };
        var copy = new DynamicRecordFieldItem(definition, null, _serializer)
        {
            MeetingsContactId = _externalEntityId,
            IsEditing = false
        };
        copy.RestoreSerializedValue(source.SerializeValue());
        block.Fields.Add(copy);
        return copy;
    }

    public async Task<DynamicRecordFieldItem> CopyStandaloneFieldAsync(
        DynamicRecordFieldItem source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isDraft)
            throw new InvalidOperationException("La copie doit être effectuée dans une transaction de structure.");
        if (!StandaloneFields.Contains(source) || source.IsStructureProtected ||
            source.IsMeetings || source.IsAgendaHistory)
            throw new InvalidOperationException("Ce champ autonome ne peut pas être copié.");

        var definition = new FieldDefinition
        {
            Id = Guid.NewGuid(),
            BlockDefinitionId = Guid.Empty,
            Label = source.Label,
            FieldType = source.FieldType,
            DisplayOrder = StandaloneFields.Count,
            OptionsJson = source.Definition.OptionsJson
        };
        var copy = new DynamicRecordFieldItem(definition, null, _serializer)
        {
            MeetingsContactId = _externalEntityId,
            IsEditing = false
        };
        copy.RestoreSerializedValue(source.SerializeValue());
        StandaloneFields.Add(copy);

        var pageIndex = _pages.FindIndex(page => page.Id == SelectedPageId);
        if (pageIndex >= 0)
        {
            var page = _pages[pageIndex];
            var items = page.Items.ToList();
            var sourceIndex = items.FindIndex(item =>
                string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) &&
                item.FieldId == source.Id);
            var insertionIndex = sourceIndex >= 0 ? sourceIndex + 1 : items.Count;
            items.Insert(insertionIndex, new DynamicFormTemplatePageItem("Field", null, copy.Id, insertionIndex));
            _pages[pageIndex] = page with
            {
                Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
            };
        }
        OnPropertyChanged(nameof(Pages));
        OnPropertyChanged(nameof(DisplayBlocks));
        return copy;
    }

    public async Task<DynamicRecordBlockItem> CopyBlockAsync(
        DynamicRecordBlockItem source,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_isDraft)
            throw new InvalidOperationException("La copie doit être effectuée dans une transaction de structure.");
        if (!Blocks.Contains(source) || source.IsStandaloneGroup || source.IsSystemRequired || source.IsAgendaWidget || source.IsAgendaHistoryList ||
            source.Fields.Any(field => field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory))
            throw new InvalidOperationException("Ce bloc contient des éléments système et ne peut pas être copié.");

        var blockId = Guid.NewGuid();
        var copy = new DynamicRecordBlockItem(blockId, source.Name, []);
        foreach (var original in source.Fields)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var definition = new FieldDefinition
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = blockId,
                Label = original.Label,
                FieldType = original.FieldType,
                DisplayOrder = copy.Fields.Count,
                OptionsJson = original.Definition.OptionsJson
            };
            var field = new DynamicRecordFieldItem(definition, null, _serializer)
            {
                MeetingsContactId = _externalEntityId,
                IsEditing = false
            };
            field.RestoreSerializedValue(original.SerializeValue());
            copy.Fields.Add(field);
        }

        Blocks.Add(copy);
        var pageIndex = _pages.FindIndex(page => page.Id == SelectedPageId);
        if (pageIndex >= 0)
        {
            var page = _pages[pageIndex];
            var sourceIndex = page.Items.ToList().FindIndex(item =>
                string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                item.BlockId == source.BlockDefinitionId);
            var items = page.Items.ToList();
            var insertAt = sourceIndex >= 0 ? sourceIndex + 1 : items.Count;
            items.Insert(insertAt, new DynamicFormTemplatePageItem("Block", blockId, null, insertAt));
            _pages[pageIndex] = page with
            {
                Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
            };
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(DisplayBlocks));
        }
        return copy;
    }

    public async Task DeleteBlockAsync(
        DynamicRecordBlockItem block,
        CancellationToken cancellationToken = default)
    {
        if (_isDraft)
        {
            if (block.IsSystemRequired || block.IsAgendaWidget || block.IsAgendaHistoryList ||
                block.Fields.Any(field => field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory))
                throw new InvalidOperationException("Ce bloc contient des éléments système protégés.");

            PushStructureUndo();
            Blocks.Remove(block);
            _pages = DynamicFormPageLayoutOperations.RemoveBlockReference(_pages, block.BlockDefinitionId).ToList();
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(DisplayBlocks));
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

    public async Task MoveFieldToIndexAsync(
        DynamicRecordBlockItem block,
        DynamicRecordFieldItem field,
        int targetIndex,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(field);
        if (block.IsStandaloneGroup || !block.Fields.Contains(field))
            return;

        var destinationIndex = Math.Clamp(targetIndex, 0, block.Fields.Count - 1);
        var sourceIndex = block.Fields.IndexOf(field);
        if (sourceIndex < 0 || sourceIndex == destinationIndex)
            return;

        if (_isDraft)
            PushStructureUndo();
        else
            await _formService.MoveFieldToIndexAsync(
                block.BlockDefinitionId, field.Id, destinationIndex, cancellationToken);

        block.Fields.RemoveAt(sourceIndex);
        block.Fields.Insert(destinationIndex, field);
        for (var index = 0; index < block.Fields.Count; index++)
            block.Fields[index].Definition.DisplayOrder = index;

        if (!_isDraft)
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
        _structureHistory.Clear();
        NotifyStructureHistoryChanged();
        OnPropertyChanged(nameof(IsDraft));
    }

    public async Task SaveTemplateChangesAsync(CancellationToken cancellationToken = default)
    {
        if (!_isDraft)
            return;

        await WriteStructureAsync(cancellationToken);

        _isDraft = false;
        _structureHistory.Clear();
        NotifyStructureHistoryChanged();
        OnPropertyChanged(nameof(IsDraft));
        foreach (var field in AllFields)
            field.IsEditing = false;
        if (!_structureOnlyExternalDraft)
            await RefreshMeetingsAsync(cancellationToken);
        await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
    }

    private async Task WriteStructureAsync(CancellationToken cancellationToken)
    {
        var blocks = Blocks.Select((block, blockOrder) =>
            new DynamicFormTemplateBlock(
                block.BlockDefinitionId,
                block.Name?.Trim() ?? string.Empty,
                blockOrder,
                block.Fields.Select((field, fieldOrder) =>
                    new DynamicFormTemplateField(
                        field.Id,
                        field.Label?.Trim() ?? string.Empty,
                        field.FieldType,
                        fieldOrder,
                        field.Definition.OptionsJson)).ToArray()))
            .ToArray();
        var standaloneFields = StandaloneFields.Select((field, index) =>
            new DynamicFormTemplateField(
                field.Id,
                field.Label?.Trim() ?? string.Empty,
                field.FieldType,
                index,
                field.Definition.OptionsJson))
            .ToArray();

        await _formService.ReplaceStructureAsync(
            _templateId, blocks, standaloneFields, _pages, cancellationToken);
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

}

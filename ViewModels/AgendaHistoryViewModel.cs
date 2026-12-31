using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class AgendaHistoryViewModel : ObservableObject, IAgendaHistoryPreviewService
{
    private readonly IListPresetService _presetService;
    private readonly IMeetingRepository _meetingRepository;
    private readonly IContactRepository _contactRepository;
    private readonly IListSynchronizationService _synchronizationService;
    private readonly IListRepository _listRepository;
    private readonly IDynamicFormRecordRepository _recordRepository;
    private readonly IDynamicFormTemplateCatalog _templateCatalog;
    private readonly DynamicFieldValueSerializer _serializer;
    private readonly IAutomaticBackupService _automaticBackupService;
    private int _maxVisibleOccurrences = 3;
    private Guid _recordTemplateId;
    private Guid _requiredBlockId;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public AgendaHistoryViewModel(
        IListPresetService presetService,
        IMeetingRepository meetingRepository,
        IContactRepository contactRepository,
        IListSynchronizationService synchronizationService,
        IListRepository listRepository,
        IDynamicFormRecordRepository recordRepository,
        IDynamicFormTemplateCatalog templateCatalog,
        DynamicFieldValueSerializer serializer,
        IAutomaticBackupService automaticBackupService)
    {
        _presetService = presetService ?? throw new ArgumentNullException(nameof(presetService));
        _meetingRepository = meetingRepository ?? throw new ArgumentNullException(nameof(meetingRepository));
        _contactRepository = contactRepository ?? throw new ArgumentNullException(nameof(contactRepository));
        _synchronizationService = synchronizationService ?? throw new ArgumentNullException(nameof(synchronizationService));
        _listRepository = listRepository ?? throw new ArgumentNullException(nameof(listRepository));
        _recordRepository = recordRepository ?? throw new ArgumentNullException(nameof(recordRepository));
        _templateCatalog = templateCatalog ?? throw new ArgumentNullException(nameof(templateCatalog));
        _serializer = serializer ?? throw new ArgumentNullException(nameof(serializer));
        _automaticBackupService = automaticBackupService ?? throw new ArgumentNullException(nameof(automaticBackupService));
    }

    public ObservableCollection<AgendaHistoryRecordItem> Records { get; } = [];

    public Guid RecordTemplateId => _recordTemplateId;

    public async Task<(EntityRecordModel Record, TemplateDefinition Template, Guid RequiredBlockId)> GetRecordEditorContextAsync(
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        if (recordId == Guid.Empty)
            throw new ArgumentException("Le rendez-vous est obligatoire.", nameof(recordId));

        var applicationRecord = await _recordRepository.GetRecordAsync(recordId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche du rendez-vous est introuvable.");
        if (applicationRecord.TemplateId != _recordTemplateId)
            throw new InvalidOperationException("Le modèle de ce rendez-vous ne correspond plus à l'historique.");

        var catalogTemplate = await _templateCatalog.GetByIdAsync(applicationRecord.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("Le modèle de fiche du rendez-vous est introuvable.");

        var requiredBlockId = _requiredBlockId;
        // The catalog and record are detached Application read models. Build the
        // MAUI compatibility aggregates away from the UI thread so a large history
        // template cannot monopolize Android's main looper during editor navigation.
        return await Task.Run(() =>
        {
            var template = new TemplateDefinition
            {
                Template = new EntityTemplate
                {
                    Id = catalogTemplate.Id,
                    WorkspaceId = catalogTemplate.WorkspaceId,
                    OwnerEntityId = catalogTemplate.OwnerEntityId,
                    OwnerEntityType = catalogTemplate.OwnerEntityType,
                    Name = catalogTemplate.Name,
                    EntityType = catalogTemplate.EntityType,
                    IsReusable = catalogTemplate.IsReusable,
                    IsSystem = catalogTemplate.IsSystem,
                    CreatedAt = catalogTemplate.CreatedAt,
                    UpdatedAt = catalogTemplate.UpdatedAt
                },
                Blocks = catalogTemplate.Blocks.Select(block => new BlockDefinitionModel
                {
                    Block = new BlockDefinition
                    {
                        Id = block.Id,
                        TemplateId = catalogTemplate.Id,
                        Name = block.Name,
                        DisplayOrder = block.DisplayOrder
                    },
                    Fields = block.Fields.Select(field => new FieldDefinition
                    {
                        Id = field.Id,
                        BlockDefinitionId = block.Id,
                        Label = field.Label,
                        FieldType = field.FieldType,
                        DisplayOrder = field.DisplayOrder,
                        OptionsJson = field.OptionsJson
                    }).ToList()
                }).ToList(),
                Pages = (catalogTemplate.Pages ?? []).ToList(),
                StandaloneFields = (catalogTemplate.StandaloneFields ?? [])
                    .Select(field => new FieldDefinition
                    {
                        Id = field.Id,
                        BlockDefinitionId = Guid.Empty,
                        Label = field.Label,
                        FieldType = field.FieldType,
                        DisplayOrder = field.DisplayOrder,
                        OptionsJson = field.OptionsJson
                    }).ToList()
            };
            if (requiredBlockId == Guid.Empty)
                throw new InvalidOperationException("L’identifiant de la section obligatoire du rendez-vous n’est pas configuré.");
            if (!template.Blocks.Any(block => block.Block.Id == requiredBlockId))
                throw new InvalidOperationException("La section obligatoire du rendez-vous n'est pas présente dans le modèle chargé.");
            var record = new EntityRecordModel
            {
                Record = new EntityRecord
                {
                    Id = applicationRecord.Id,
                    WorkspaceId = applicationRecord.WorkspaceId,
                    TemplateId = applicationRecord.TemplateId,
                    ExternalEntityId = applicationRecord.ExternalEntityId,
                    EntityType = applicationRecord.EntityType,
                    CreatedAt = applicationRecord.CreatedAt,
                    UpdatedAt = applicationRecord.UpdatedAt
                },
                Blocks = applicationRecord.Blocks.Select(block => new BlockInstanceModel
                {
                    Block = new BlockInstance
                    {
                        Id = block.Id,
                        EntityRecordId = applicationRecord.Id,
                        BlockDefinitionId = block.BlockDefinitionId,
                        Name = block.Name,
                        DisplayOrder = block.DisplayOrder
                    },
                    Values = block.Values.Select(value => new FieldValue
                    {
                        Id = value.Id,
                        EntityRecordId = applicationRecord.Id,
                        FieldDefinitionId = value.FieldDefinitionId,
                        ValueJson = value.ValueJson,
                        UpdatedAt = value.UpdatedAt
                    }).ToList()
                }).ToList(),
                StandaloneFields = (applicationRecord.StandaloneFields ?? [])
                    .Select(field => new StandaloneFieldValueModel
                    {
                        Definition = new FieldDefinition
                        {
                            Id = field.Definition.Id,
                            BlockDefinitionId = Guid.Empty,
                            Label = field.Definition.Label,
                            FieldType = field.Definition.FieldType,
                            DisplayOrder = field.Definition.DisplayOrder,
                            OptionsJson = field.Definition.OptionsJson
                        },
                        Value = field.Value is null ? null : new FieldValue
                        {
                            Id = field.Value.Id,
                            EntityRecordId = applicationRecord.Id,
                            FieldDefinitionId = field.Value.FieldDefinitionId,
                            ValueJson = field.Value.ValueJson,
                            UpdatedAt = field.Value.UpdatedAt
                        }
                    }).ToList()
            };
            return (record, template, requiredBlockId);
        }, cancellationToken);
    }

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string errorMessage = string.Empty;

    [ObservableProperty]
    private string title = "Historique agenda";


    public async Task LoadAsync(Guid contactId, CancellationToken cancellationToken = default)
    {
        if (contactId == Guid.Empty)
            throw new ArgumentException("Le contact est obligatoire.", nameof(contactId));

        try
        {
            IsLoading = true;
            ErrorMessage = string.Empty;
            var preset = await _presetService.GetOrCreateAgendaHistoryAsync(contactId, cancellationToken);
            var list = preset.Definition;
            var syncResult = await _synchronizationService.SynchronizeAsync(list.Id, contactId, "Client", cancellationToken);
            var needsBackup = preset.Created || syncResult.CreatedRecords > 0 ||
                syncResult.UpdatedRecords > 0 || syncResult.MarkedOutOfCriteria > 0;

            _recordTemplateId = list.RecordTemplateId;
            var criteria = JsonSerializer.Deserialize<AgendaListCriteria>(list.CriteriaJson, JsonOptions);
            _requiredBlockId = criteria?.RequiredBlockId ?? Guid.Empty;
            var template = await _templateCatalog.GetByIdAsync(list.RecordTemplateId, cancellationToken)
                ?? throw new InvalidOperationException("Le modèle de fiche de l’historique est introuvable.");
            var fields = (template.Blocks.SelectMany(block => block.Fields)
                    .Concat(template.StandaloneFields ?? []))
                .ToDictionary(field => field.Id);
            var display = JsonSerializer.Deserialize<ListDisplayDefinition>(list.DisplayDefinitionJson, JsonOptions)
                ?? new ListDisplayDefinition(1, [], null, true);
            _maxVisibleOccurrences = Math.Clamp(display.MaxVisibleOccurrences, 1, 50);
            var sourceMappings = JsonSerializer.Deserialize<List<ListFieldSourceMapping>>(list.FieldMappingsJson, JsonOptions)
                ?? [];

            // The contact's embedded Agenda widget reads this exact repository
            // directly. Reconcile any missing list projection by the same immutable
            // Meeting.Id so the history can never silently omit a visible meeting.
            if (await EnsureMissingMeetingLinksAsync(list, contactId, sourceMappings, cancellationToken))
                needsBackup = true;
            if (needsBackup)
                await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);

            var mappedSummaryId = sourceMappings.FirstOrDefault(mapping =>
                string.Equals(mapping.SourceFieldKey, "agenda.notes", StringComparison.OrdinalIgnoreCase))
                ?.FieldDefinitionId;
            var reportFieldId = criteria?.SummaryFieldId ?? mappedSummaryId;
            var reportField = reportFieldId is Guid summaryId && fields.TryGetValue(summaryId, out var summaryDefinition)
                ? summaryDefinition
                : null;
            var commentsField = criteria?.CommentsFieldId is Guid commentsId &&
                                fields.TryGetValue(commentsId, out var commentsDefinition)
                ? commentsDefinition
                : null;
            var urlField = criteria?.UrlFieldId is Guid urlId && fields.TryGetValue(urlId, out var urlDefinition)
                ? urlDefinition
                : null;
            var documentField = criteria?.DocumentsFieldId is Guid documentsId &&
                                fields.TryGetValue(documentsId, out var documentsDefinition)
                ? documentsDefinition
                : null;
            // Optional enrichment fields can be removed from a customized template
            // while old list criteria still retain their IDs. Treat those references
            // as stale metadata, not as a reason to make the entire appointment
            // history unavailable. Existing record values are left untouched; only
            // valid definitions are exposed to the UI.
            if (reportFieldId is not null && reportField is null)
                reportFieldId = null;
            if (criteria?.CommentsFieldId is not null && commentsField is null ||
                criteria?.DocumentsFieldId is not null && documentField is null ||
                criteria?.UrlFieldId is not null && urlField is null)
            {
                var repairedCriteria = criteria with
                {
                    CommentsFieldId = commentsField is null ? null : criteria.CommentsFieldId,
                    DocumentsFieldId = documentField is null ? null : criteria.DocumentsFieldId,
                    UrlFieldId = urlField is null ? null : criteria.UrlFieldId,
                    SummaryFieldId = reportFieldId
                };
                var repairedJson = JsonSerializer.Serialize(repairedCriteria, JsonOptions);
                if (!string.Equals(repairedJson, list.CriteriaJson, StringComparison.Ordinal))
                {
                    list = await _listRepository.SaveAsync(list with
                    {
                        CriteriaJson = repairedJson,
                        UpdatedAt = DateTime.UtcNow
                    }, cancellationToken);
                }
                criteria = repairedCriteria;
            }

            var links = await _listRepository.GetSourceLinksAsync(list.Id, cancellationToken);
            var records = new List<AgendaHistoryRecordItem>();
            foreach (var link in links.Where(link => link.IsInCriteria || link.SourceMissing))
            {
                cancellationToken.ThrowIfCancellationRequested();
                var record = await _recordRepository.GetRecordAsync(link.EntityRecordId, cancellationToken);
                if (record is null || record.TemplateId != list.RecordTemplateId)
                    continue;

                var values = record.Blocks.SelectMany(block => block.Values)
                    .Concat((record.StandaloneFields ?? []).Where(field => field.Value is not null)
                        .Select(field => field.Value!))
                    .ToDictionary(value => value.FieldDefinitionId, value => value.ValueJson);

                Guid GetMappedFieldId(string sourceFieldKey)
                {
                    var matches = sourceMappings.Where(mapping =>
                        string.Equals(mapping.SourceFieldKey, sourceFieldKey, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (matches.Length > 1)
                        throw new InvalidOperationException(
                            $"La configuration de l'historique contient plusieurs mappings pour « {sourceFieldKey} ».");
                    return matches.Length == 1 ? matches[0].FieldDefinitionId : Guid.Empty;
                }

                string ReadSource(string sourceFieldKey)
                {
                    var matches = sourceMappings.Where(mapping =>
                        string.Equals(mapping.SourceFieldKey, sourceFieldKey, StringComparison.OrdinalIgnoreCase)).ToArray();
                    if (matches.Length > 1)
                        throw new InvalidOperationException(
                            $"La configuration de l'historique contient plusieurs mappings pour « {sourceFieldKey} ».");
                    return matches.Length == 1 && values.TryGetValue(matches[0].FieldDefinitionId, out var json)
                        ? _serializer.DeserializeTextValue(json)
                        : string.Empty;
                }

                var date = ReadSource("agenda.date");
                var time = ReadSource("agenda.startTime");
                var endTime = ReadSource("agenda.endTime");
                var document = documentField is not null && values.TryGetValue(documentField.Id, out var documentJson)
                    ? _serializer.Deserialize<DocumentValue>(documentJson)
                    : null;
                var sourceMappingsByField = sourceMappings.ToDictionary(mapping => mapping.FieldDefinitionId);
                AgendaHistoryDisplayCell CreateTemplateCell(DynamicFormTemplateField field)
                {
                    var value = values.TryGetValue(field.Id, out var valueJson)
                        ? _serializer.DeserializeTextValue(valueJson)
                        : string.Empty;
                    var isSourceBacked = sourceMappingsByField.TryGetValue(field.Id, out var sourceMapping);
                    var canManuallyFillSourceValue = isSourceBacked && sourceMapping is { Required: false } &&
                        string.IsNullOrWhiteSpace(value);
                    var isSummaryField = reportFieldId is Guid configuredSummaryId &&
                        field.Id == configuredSummaryId;
                    var isCommentField = criteria?.CommentsFieldId is Guid configuredCommentsId &&
                        field.Id == configuredCommentsId;
                    var supportedForEditing = field.FieldType is FieldType.ShortText or FieldType.LongText or
                        FieldType.Number or FieldType.Date or FieldType.Email or FieldType.Url or
                        FieldType.Comment or FieldType.Checkbox or FieldType.Dropdown;
                    var options = DeserializeDropdownOptions(field.OptionsJson);
                    return new AgendaHistoryDisplayCell
                    {
                        FieldDefinitionId = field.Id,
                        Label = field.Label,
                        Value = value,
                        FieldType = field.FieldType,
                        IsSourceBacked = isSourceBacked,
                        IsRequired = sourceMapping?.Required ?? false,
                        // Notes and comments belong to the appointment history itself,
                        // not to the synchronized source contact fields. They must remain editable.
                        IsEditable = isSummaryField || isCommentField || field.FieldType == FieldType.Comment ||
                            (supportedForEditing && (!isSourceBacked || canManuallyFillSourceValue)),
                        Options = new ObservableCollection<string>(options)
                    };
                }

                // The appointment's native data is rendered once in the fixed
                // read-only header below. Keep mapped core fields out of the
                // customizable blocks; only Summary remains editable in that header.
                var coreFieldIds = sourceMappingsByField.Keys.ToHashSet();
                var recordBlocks = template.Blocks
                    .OrderBy(block => block.DisplayOrder)
                    .Select(block => new AgendaHistoryBlockItem(
                        block.Name,
                        block.Fields
                            // Summary has one canonical editor in the dedicated
                            // header. Excluding it here prevents a second control with
                            // the same FieldDefinitionId and a second, conflicting lock.
                            .Where(field => field.FieldType != FieldType.Document &&
                                !coreFieldIds.Contains(field.Id) &&
                                !(reportFieldId is Guid summaryId && field.Id == summaryId))
                            .OrderBy(field => field.DisplayOrder)
                            .Select(CreateTemplateCell),
                        block.Id))
                    .Where(block => block.Fields.Count > 0)
                    .ToList();
                var standaloneCells = (template.StandaloneFields ?? [])
                    .Where(field => field.FieldType != FieldType.Document)
                    .OrderBy(field => field.DisplayOrder)
                    .Select(CreateTemplateCell)
                    .ToArray();
                if (standaloneCells.Length > 0)
                    recordBlocks.Add(new AgendaHistoryBlockItem("Autres informations", standaloneCells));

                var displayCells = display.Columns.OrderBy(column => column.DisplayOrder)
                    .Select(column =>
                    {
                        var field = fields.GetValueOrDefault(column.FieldDefinitionId);
                        var displayValue = values.TryGetValue(column.FieldDefinitionId, out var json)
                            ? _serializer.DeserializeTextValue(json)
                            : string.Empty;
                        var fieldType = field?.FieldType ?? FieldType.ShortText;
                        var isCommentField = criteria?.CommentsFieldId is Guid commentsId &&
                            column.FieldDefinitionId == commentsId;
                        var isSourceBacked = sourceMappingsByField.TryGetValue(column.FieldDefinitionId, out var sourceMapping);
                        var canManuallyFillSourceValue = isSourceBacked && sourceMapping is { Required: false } &&
                            string.IsNullOrWhiteSpace(displayValue);
                        return new AgendaHistoryDisplayCell
                        {
                            FieldDefinitionId = column.FieldDefinitionId,
                            Label = field?.Label ?? column.Label,
                            Value = displayValue,
                            FieldType = fieldType,
                            IsSourceBacked = isSourceBacked,
                            IsRequired = column.Required,
                            IsEditable = field is not null &&
                                (isCommentField || fieldType == FieldType.Comment ||
                                 (!isSourceBacked || canManuallyFillSourceValue) &&
                                 fieldType is FieldType.ShortText or FieldType.Number or FieldType.Date or
                                     FieldType.Email or FieldType.Url)
                        };
                    })
                    .ToArray();

                var commentPreview = criteria?.CommentsFieldId is Guid commentId
                    ? recordBlocks.SelectMany(block => block.Fields)
                        .FirstOrDefault(cell => cell.FieldDefinitionId == commentId)?.Value ?? string.Empty
                    : string.Empty;

                records.Add(new AgendaHistoryRecordItem
                {
                    RecordId = record.Id,
                    DateText = date,
                    TimeText = time,
                    EndTimeText = endTime,
                    Client = ReadSource("agenda.client"),
                    Subject = ReadSource("agenda.title"),
                    Status = link.SourceMissing ? "Source supprimée" : ReadSource("agenda.status"),
                    Location = ReadSource("agenda.location"),
                    ClientFieldId = GetMappedFieldId("agenda.client"),
                    DateFieldId = GetMappedFieldId("agenda.date"),
                    StartTimeFieldId = GetMappedFieldId("agenda.startTime"),
                    SubjectFieldId = GetMappedFieldId("agenda.title"),
                    StatusFieldId = GetMappedFieldId("agenda.status"),
                    LocationFieldId = GetMappedFieldId("agenda.location"),
                    SourceMissing = link.SourceMissing,
                    Report = reportField is not null && values.TryGetValue(reportField.Id, out var report) ? _serializer.DeserializeTextValue(report) : string.Empty,
                    Comments = commentsField is not null && values.TryGetValue(commentsField.Id, out var comments)
                        ? _serializer.DeserializeTextValue(comments)
                        : commentPreview,
                    Url = urlField is not null && values.TryGetValue(urlField.Id, out var url) ? _serializer.DeserializeTextValue(url) : string.Empty,
                    DocumentFileName = document?.FileName ?? string.Empty,
                    DocumentPath = document?.FilePath ?? string.Empty,
                    DisplayCells = new ObservableCollection<AgendaHistoryDisplayCell>(displayCells),
                    Blocks = new ObservableCollection<AgendaHistoryBlockItem>(recordBlocks),
                    ReportFieldId = reportField?.Id ?? Guid.Empty,
                    CommentsFieldId = commentsField?.Id ?? Guid.Empty,
                    UrlFieldId = urlField?.Id ?? Guid.Empty,
                    DocumentFieldId = documentField?.Id ?? Guid.Empty
                });
            }

            var sorted = records.OrderByDescending(item => ParseDate(item.DateText)).ThenByDescending(item => item.TimeText).ToArray();
            Records.Clear();
            foreach (var item in sorted)
                Records.Add(item);
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            throw;
        }
        finally
        {
            IsLoading = false;
        }
    }

    private async Task<bool> EnsureMissingMeetingLinksAsync(
        ListDefinition list,
        Guid contactId,
        IReadOnlyList<ListFieldSourceMapping> mappings,
        CancellationToken cancellationToken)
    {
        var criteria = JsonSerializer.Deserialize<AgendaListCriteria>(list.CriteriaJson, JsonOptions)
            ?? new AgendaListCriteria(ContactId: contactId);
        if (criteria.OnlyPast && criteria.OnlyFuture)
            throw new InvalidOperationException("Les critères Agenda ne peuvent pas demander uniquement les rendez-vous passés et futurs simultanément.");

        var now = DateTime.Now;
        var meetings = (await _meetingRepository.GetForContactAsync(contactId, cancellationToken))
            .Where(meeting => criteria.IncludeCancelled || meeting.Status != MeetingStatus.Cancelled)
            .Where(meeting => !criteria.StartAtOrAfter.HasValue || meeting.StartAt >= criteria.StartAtOrAfter.Value)
            .Where(meeting => !criteria.StartAtBefore.HasValue || meeting.StartAt < criteria.StartAtBefore.Value)
            .Where(meeting => !criteria.OnlyPast || meeting.StartAt < now)
            .Where(meeting => !criteria.OnlyFuture || meeting.StartAt >= now)
            .ToArray();
        var contact = await _contactRepository.GetByIdAsync(contactId, cancellationToken);
        var contactName = contact is null
            ? string.Empty
            : string.Join(" ", new[] { contact.FirstName, contact.LastName }
                .Where(part => !string.IsNullOrWhiteSpace(part))).Trim();
        if (string.IsNullOrWhiteSpace(contactName))
            contactName = contact?.Identity ?? string.Empty;
        var links = await _listRepository.GetSourceLinksAsync(list.Id, cancellationToken);
        var changed = false;
        var linksByMeetingId = links
            .Where(link => string.Equals(link.DataSourceKey, "agenda", StringComparison.OrdinalIgnoreCase))
            .GroupBy(link => link.SourceOccurrenceId, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);

        foreach (var meeting in meetings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourceId = meeting.Id.ToString("D");
            if (linksByMeetingId.TryGetValue(sourceId, out var existingLink))
            {
                if (!existingLink.IsInCriteria || existingLink.SourceMissing)
                {
                    await _listRepository.SaveSourceLinkAsync(existingLink with
                    {
                        IsInCriteria = true,
                        SourceMissing = false,
                        LastSynchronizedAt = DateTime.UtcNow
                    }, cancellationToken);
                    changed = true;
                }
                continue;
            }

            var sourceValues = new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["agenda.contactId"] = meeting.ContactId?.ToString("D"),
                ["agenda.client"] = contactName,
                ["agenda.date"] = meeting.StartAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                ["agenda.startAt"] = meeting.StartAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                ["agenda.startTime"] = meeting.StartAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                ["agenda.endAt"] = meeting.EndAt.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
                ["agenda.endTime"] = meeting.EndAt.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture),
                ["agenda.title"] = meeting.Title,
                ["agenda.status"] = meeting.Status.ToString(),
                ["agenda.location"] = meeting.Location,
                ["agenda.meetingAddress"] = meeting.MeetingAddress is null
                    ? null
                    : JsonSerializer.Serialize(meeting.MeetingAddress),
                ["agenda.notes"] = meeting.Notes
            };
            var values = new Dictionary<Guid, string>();
            foreach (var mapping in mappings)
            {
                if (!sourceValues.TryGetValue(mapping.SourceFieldKey, out var sourceValue) ||
                    string.IsNullOrWhiteSpace(sourceValue))
                {
                    if (mapping.Required)
                        throw new InvalidOperationException(
                            $"Le rendez-vous {sourceId} ne fournit pas la donnée obligatoire « {mapping.SourceFieldKey} ».");
                    continue;
                }

                values[mapping.FieldDefinitionId] = JsonSerializer.Serialize(sourceValue, JsonOptions);
            }

            var record = await _recordRepository.CreateRecordAsync(list.RecordTemplateId, cancellationToken);
            if (values.Count > 0)
                await _recordRepository.SaveFieldValuesAsync(record.Id, values, cancellationToken);

            await _listRepository.SaveSourceLinkAsync(new ListRecordSourceLink(
                Guid.Empty,
                list.WorkspaceId,
                list.Id,
                "agenda",
                sourceId,
                record.Id,
                true,
                false,
                DateTime.UtcNow), cancellationToken);
            linksByMeetingId[sourceId] = new ListRecordSourceLink(
                Guid.Empty, list.WorkspaceId, list.Id, "agenda", sourceId, record.Id, true, false, DateTime.UtcNow);
            changed = true;
        }

        return changed;
    }

    public async Task<AgendaHistoryPreviewResult> GetPreviewAsync(
        Guid contactId,
        bool isExpanded = false,
        CancellationToken cancellationToken = default)
    {
        await LoadAsync(contactId, cancellationToken);
        var items = Records
            .Take(isExpanded ? Records.Count : _maxVisibleOccurrences)
            .Select(item => new AgendaHistoryPreviewItem(
                item.RecordId,
                item.DateText,
                item.TimeText,
                item.Subject,
                item.Status,
                item.Client,
                item.Location,
                item.Report,
                item.IsDateVisible,
                item.IsTimeVisible,
                item.IsSubjectVisible,
                item.IsStatusVisible,
                item.IsClientVisible,
                item.IsLocationVisible,
                item.IsSummaryVisible))
            .ToArray();
        return new AgendaHistoryPreviewResult(items, Records.Count, _maxVisibleOccurrences);
    }

    public async Task SaveDetailsAsync(
        AgendaHistoryRecordItem item,
        CancellationToken cancellationToken = default,
        bool validateRequired = true)
    {
        ArgumentNullException.ThrowIfNull(item);
        var values = new Dictionary<Guid, string>();
        var editableCells = item.Blocks.SelectMany(block => block.Fields)
            .Where(cell => cell.IsEditable)
            .ToArray();

        // The fixed Summary editor binds to item.Report. Synchronize that
        // authoritative value into the dynamic field cell before serializing,
        // so the cell and the fixed editor can never overwrite each other.
        var summaryCell = item.ReportFieldId == Guid.Empty
            ? null
            : editableCells.FirstOrDefault(cell => cell.FieldDefinitionId == item.ReportFieldId);
        if (summaryCell is not null && item.ReportFieldId != Guid.Empty)
            summaryCell.Value = item.Report ?? string.Empty;

        foreach (var cell in editableCells)
        {
            if (validateRequired && cell.IsRequired && string.IsNullOrWhiteSpace(cell.Value))
                throw new InvalidOperationException($"Le champ « {cell.Label} » est obligatoire.");
            values[cell.FieldDefinitionId] = SerializeDisplayCell(cell);
        }

        // Compatibility with records created before the block-based record template.
        if (editableCells.Length == 0)
        {
            foreach (var cell in item.DisplayCells.Where(cell => cell.IsEditable))
            {
                if (validateRequired && cell.IsRequired && string.IsNullOrWhiteSpace(cell.Value))
                    throw new InvalidOperationException($"Le champ « {cell.Label} » est obligatoire.");
                values[cell.FieldDefinitionId] = SerializeDisplayCell(cell);
            }
        }
        // The fixed Summary editor binds to AgendaHistoryRecordItem.Report,
        // while the same field can also be represented by a dynamic cell.
        // The dedicated editor is the authoritative value: always overwrite the
        // cell snapshot so a stale cell cannot silently replace the user's text.
        if (item.ReportFieldId != Guid.Empty)
            values[item.ReportFieldId] = _serializer.Serialize(FieldType.LongText, item.Report);

        // The dynamic Comments cell is authoritative when present. The legacy
        // property is only a fallback for records without that dynamic cell.
        var commentsCell = editableCells.FirstOrDefault(cell =>
            cell.FieldDefinitionId == item.CommentsFieldId);
        if (item.CommentsFieldId != Guid.Empty && commentsCell is null)
            values[item.CommentsFieldId] = _serializer.Serialize(FieldType.LongText, item.Comments);
        if (item.UrlFieldId != Guid.Empty && !values.ContainsKey(item.UrlFieldId))
            values[item.UrlFieldId] = _serializer.Serialize(FieldType.Url, item.Url);

        var urlCell = item.UrlFieldId == Guid.Empty
            ? null
            : editableCells.FirstOrDefault(cell => cell.FieldDefinitionId == item.UrlFieldId);
        if (urlCell is not null)
            item.Url = urlCell.Value;

        if (values.Count > 0)
        {
            await _recordRepository.SaveFieldValuesAsync(item.RecordId, values, cancellationToken);
            var savedComment = item.CommentsFieldId == Guid.Empty
                ? null
                : editableCells.FirstOrDefault(cell => cell.FieldDefinitionId == item.CommentsFieldId);
            if (savedComment is not null)
                item.Comments = savedComment.Value;
            var savedSummary = item.ReportFieldId == Guid.Empty
                ? null
                : editableCells.FirstOrDefault(cell => cell.FieldDefinitionId == item.ReportFieldId);
            if (savedSummary is not null)
            {
                item.Report = savedSummary.Value;
                var previewSummary = item.DisplayCells.FirstOrDefault(cell =>
                    cell.FieldDefinitionId == item.ReportFieldId);
                if (previewSummary is not null)
                    previewSummary.Value = savedSummary.Value;
            }
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        }
    }

    public async Task AttachDocumentAsync(
        AgendaHistoryRecordItem item,
        Stream source,
        string fileName,
        string? contentType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.DocumentFieldId == Guid.Empty)
            throw new InvalidOperationException("Le champ Documents est absent du modèle de fiche.");
        ArgumentNullException.ThrowIfNull(source);
        var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
        Directory.CreateDirectory(documentsDirectory);
        var destination = DocumentStoragePath.CreateDestinationPath(documentsDirectory, fileName);
        var previousPath = item.DocumentPath;
        var fieldValuePersisted = false;
        try
        {
            await DocumentStoragePath.CopyToFileAsync(source, destination);

            var document = new DocumentValue
            {
                FileName = fileName,
                FilePath = destination,
                ContentType = contentType
            };
            var json = _serializer.Serialize(FieldType.Document, document);
            await _recordRepository.SaveFieldValuesAsync(
                item.RecordId,
                new Dictionary<Guid, string> { [item.DocumentFieldId] = json },
                cancellationToken);
            fieldValuePersisted = true;

            item.DocumentFileName = fileName;
            item.DocumentPath = destination;
            await _automaticBackupService.SaveAfterChangeAsync(cancellationToken);
        }
        catch
        {
            // Once SQLite references the new file, never delete it because a
            // subsequent backup failed. That would leave a dangling DB reference.
            if (!fieldValuePersisted && File.Exists(destination))
                File.Delete(destination);
            throw;
        }

        if (!string.IsNullOrWhiteSpace(previousPath) &&
            !string.Equals(previousPath, destination, StringComparison.Ordinal) &&
            DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, previousPath) &&
            File.Exists(previousPath))
        {
            try
            {
                File.Delete(previousPath);
            }
            catch (IOException)
            {
                // The new attachment is already saved; a stale local file is harmless.
            }
            catch (UnauthorizedAccessException)
            {
                // Keep the successful record update even if cleanup is denied.
            }
        }
    }

    private string SerializeDisplayCell(AgendaHistoryDisplayCell cell)
    {
        return cell.FieldType switch
        {
            FieldType.Number when decimal.TryParse(cell.Value,
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture,
                out var number) => _serializer.Serialize(number),
            FieldType.Number => throw new InvalidOperationException($"Le champ numérique « {cell.Label} » contient une valeur invalide."),
            FieldType.Comment => _serializer.Serialize(FieldType.Comment, new CommentValue { Text = cell.Value }),
            _ => _serializer.Serialize(cell.FieldType, cell.Value)
        };
    }

    private static string[] DeserializeDropdownOptions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try { return JsonSerializer.Deserialize<string[]>(json, JsonOptions) ?? []; }
        catch (JsonException) { return []; }
    }

    private static DateTime ParseDate(string? value) =>
        DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeLocal, out var date) ? date : DateTime.MinValue;
}

public sealed partial class AgendaHistoryBlockItem(
    string name,
    IEnumerable<AgendaHistoryDisplayCell> fields,
    Guid? blockDefinitionId = null) : ObservableObject
{
    [ObservableProperty] private bool isUnlocked;
    public Guid? BlockDefinitionId { get; } = blockDefinitionId;
    public string Name { get; } = name;
    public string Icon => Name switch
    {
        "Rendez-vous" => "calendar_days.svg",
        "Compte rendu" => "message_circle.svg",
        _ => "layers.svg"
    };
    public ObservableCollection<AgendaHistoryDisplayCell> Fields { get; } = new(fields);
}

public partial class AgendaHistoryDisplayCell : ObservableObject
{
    public Guid FieldDefinitionId { get; init; }
    public string Label { get; init; } = string.Empty;
    public string Icon => Label switch
    {
        "Client" => "user_round.svg",
        "Date" or "Date rendez-vous" or "Heure" or "Heure début" or "Heure fin" => "calendar_days.svg",
        "Lieu" => "map_pin.svg",
        "Commentaires" or "Compte rendu" => "message_circle.svg",
        "URL" => "link.svg",
        "Statut" => "tag.svg",
        "Documents" => "file_text.svg",
        _ => "file_text.svg"
    };
    public FieldType FieldType { get; init; }
    public bool IsSourceBacked { get; init; }
    public bool IsRequired { get; init; }
    public bool IsEditable { get; init; }
    public ObservableCollection<string> Options { get; init; } = [];
    public bool IsLongText => FieldType is FieldType.LongText or FieldType.Comment;
    public bool IsSimpleText => FieldType is FieldType.ShortText or FieldType.Number or FieldType.Email or FieldType.Url;
    public bool IsDate => FieldType == FieldType.Date;
    public bool IsCheckbox => FieldType == FieldType.Checkbox;
    public bool IsDropdown => FieldType == FieldType.Dropdown;
    public bool IsReadOnly => !IsEditable || !(IsSimpleText || IsLongText || IsDate || IsCheckbox || IsDropdown);

    public DateTime DateValue
    {
        get => DateTime.TryParse(Value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeLocal, out var date) ? date : DateTime.Today;
        set => Value = value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
    }

    public bool BooleanValue
    {
        get => bool.TryParse(Value, out var value) && value;
        set => Value = value.ToString();
    }

    public string? SelectedOption
    {
        get => string.IsNullOrWhiteSpace(Value) ? null : Value;
        set => Value = value ?? string.Empty;
    }

    [ObservableProperty] private string value = string.Empty;
    [ObservableProperty] private bool isUnlocked;

    partial void OnValueChanged(string value)
    {
        OnPropertyChanged(nameof(DateValue));
        OnPropertyChanged(nameof(BooleanValue));
        OnPropertyChanged(nameof(SelectedOption));
    }
}

public partial class AgendaHistoryRecordItem : ObservableObject
{
    public ObservableCollection<AgendaHistoryDisplayCell> DisplayCells { get; init; } = [];
    public ObservableCollection<AgendaHistoryBlockItem> Blocks { get; init; } = [];
    public Guid RecordId { get; init; }
    public string DateText { get; init; } = string.Empty;
    public string TimeText { get; init; } = string.Empty;
    public string EndTimeText { get; init; } = string.Empty;
    public string TimeRangeText => string.IsNullOrWhiteSpace(EndTimeText)
        ? TimeText
        : string.IsNullOrWhiteSpace(TimeText) ? EndTimeText : $"{TimeText} – {EndTimeText}";
    public string DateDayText => TryGetDate(DateText, out var date) ? date.ToString("dd") : DateText;
    public string DateMonthText => TryGetDate(DateText, out var date)
        ? date.ToString("MMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")).ToUpperInvariant()
        : string.Empty;
    public bool IsDateTileVisible => IsDateVisible || IsTimeVisible;
    private static bool TryGetDate(string value, out DateTime date) =>
        DateTime.TryParse(value, System.Globalization.CultureInfo.GetCultureInfo("fr-FR"),
            System.Globalization.DateTimeStyles.None, out date) ||
        DateTime.TryParse(value, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out date);
    public string Client { get; init; } = string.Empty;
    public string Subject { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public bool SourceMissing { get; init; }
    public string Location { get; init; } = string.Empty;
    public Guid ReportFieldId { get; init; }
    public Guid CommentsFieldId { get; init; }
    public Guid UrlFieldId { get; init; }
    public Guid ClientFieldId { get; init; }
    public Guid DateFieldId { get; init; }
    public Guid StartTimeFieldId { get; init; }
    public Guid SubjectFieldId { get; init; }
    public Guid StatusFieldId { get; init; }
    public Guid LocationFieldId { get; init; }
    public Guid DocumentFieldId { get; init; }

    [ObservableProperty] private string report = string.Empty;
    [ObservableProperty] private string comments = string.Empty;
    [ObservableProperty] private string url = string.Empty;
    [ObservableProperty] private string documentFileName = string.Empty;
    [ObservableProperty] private string documentPath = string.Empty;

    public bool HasDocument => !string.IsNullOrWhiteSpace(DocumentPath) && File.Exists(DocumentPath);
    public bool CanAttachDocument => DocumentFieldId != Guid.Empty;
    public bool HasLocation => !string.IsNullOrWhiteSpace(Location);
    public bool HasSummaryPreview => !string.IsNullOrWhiteSpace(Report);
    public bool HasSubject => !string.IsNullOrWhiteSpace(Subject);
    public bool HasStatus => !string.IsNullOrWhiteSpace(Status);
    public bool HasClient => !string.IsNullOrWhiteSpace(Client);
    public bool IsClientVisible => IsColumnVisible(ClientFieldId) && HasClient;
    public bool IsDateVisible => IsColumnVisible(DateFieldId) && !string.IsNullOrWhiteSpace(DateText);
    public bool IsTimeVisible => IsColumnVisible(StartTimeFieldId) && !string.IsNullOrWhiteSpace(TimeText);
    public bool IsSubjectVisible => IsColumnVisible(SubjectFieldId) && HasSubject;
    public bool IsStatusVisible => IsColumnVisible(StatusFieldId) && HasStatus;
    public bool IsLocationVisible => IsColumnVisible(LocationFieldId) && HasLocation;
    public bool IsSummaryVisible => IsColumnVisible(ReportFieldId) && HasSummaryPreview;

    private bool IsColumnVisible(Guid fieldDefinitionId) =>
        fieldDefinitionId != Guid.Empty &&
        DisplayCells.Any(cell => cell.FieldDefinitionId == fieldDefinitionId);
    public bool HasReportField => ReportFieldId != Guid.Empty;
    public bool HasCommentsField => CommentsFieldId != Guid.Empty;
    public bool HasCommentsPreview => !string.IsNullOrWhiteSpace(Comments);
    public bool HasUrlField => UrlFieldId != Guid.Empty;
    public bool HasUrl => Uri.TryCreate(Url, UriKind.Absolute, out var uri) &&
                          (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp);

    partial void OnDocumentPathChanged(string value) => OnPropertyChanged(nameof(HasDocument));
    partial void OnReportChanged(string value)
    {
        OnPropertyChanged(nameof(HasSummaryPreview));
        OnPropertyChanged(nameof(IsSummaryVisible));
    }
    partial void OnUrlChanged(string value) => OnPropertyChanged(nameof(HasUrl));
    partial void OnCommentsChanged(string value) => OnPropertyChanged(nameof(HasCommentsPreview));
}

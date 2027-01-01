using System.ComponentModel;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Domain.Entities;
using UltimateManager.Application.UseCases;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models.DynamicForms;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientDetailsViewModel(
    IClientService clientService,
    IClientDynamicFormQueryService dynamicFormService,
    ClientDynamicRecordViewModel dynamicRecordViewModel,
    IMapProvider mapProvider,
    IClientDetailsPersistenceService detailsPersistenceService,
    IAgendaHistoryPreviewService? agendaHistoryPreviewService = null) : ObservableObject
{
    private readonly IClientService _clientService = clientService;
    private readonly IClientDynamicFormQueryService _dynamicFormService = dynamicFormService;
    private readonly ClientDynamicRecordViewModel _dynamicRecordViewModel = dynamicRecordViewModel;
    private readonly IMapProvider _mapProvider = mapProvider;
    private readonly IClientDetailsPersistenceService _detailsPersistenceService = detailsPersistenceService;
    private readonly IAgendaHistoryPreviewService? _agendaHistoryPreviewService = agendaHistoryPreviewService;
    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private readonly object _loadSync = new();
    private CancellationTokenSource? _loadCts;
    private long _loadVersion;
    private readonly object _agendaHistoryRefreshSync = new();
    private CancellationTokenSource? _agendaHistoryRefreshCts;
    private long _agendaHistoryRefreshVersion;
    private Client? _editingClientSnapshot;
    private readonly RecordEditingSession _editingSession = new();
    private bool _isRestoringSession;
    private readonly HashSet<DynamicRecordFieldItem> _observedFields = [];
    private static readonly HashSet<string> AutoSaveProperties =
    [
        nameof(DynamicRecordFieldItem.Value), nameof(DynamicRecordFieldItem.BooleanValue),
        nameof(DynamicRecordFieldItem.DateValue), nameof(DynamicRecordFieldItem.IsDateSet),
        nameof(DynamicRecordFieldItem.PhoneNumber), nameof(DynamicRecordFieldItem.CountryCode),
        nameof(DynamicRecordFieldItem.IsPrimaryPhone), nameof(DynamicRecordFieldItem.Address),
        nameof(DynamicRecordFieldItem.Latitude), nameof(DynamicRecordFieldItem.Longitude),
        nameof(DynamicRecordFieldItem.DocumentPath)
    ];

    public string AutoSaveStatus { get; private set; } = string.Empty;

    public bool HasAutoSaveError => AutoSaveStatus.StartsWith("Échec", StringComparison.Ordinal);

    [ObservableProperty]
    private bool hasPendingChanges;

    public IReadOnlyList<DynamicRecordBlockItem> EditableDynamicBlocks => _dynamicRecordViewModel.DisplayBlocks;

    public IReadOnlyList<FieldPaletteItem> FieldPaletteItems { get; } =
    [
        new("Texte court", FieldType.ShortText), new("Texte long", FieldType.LongText),
        new("Nombre", FieldType.Number), new("Date", FieldType.Date),
        new("Téléphone", FieldType.Phone), new("Adresse", FieldType.Address),
        new("E-mail", FieldType.Email),
        new("Lien web", FieldType.Url), new("Case à cocher", FieldType.Checkbox),
        new("Commentaire", FieldType.Comment), new("Document", FieldType.Document),
    ];

    public IReadOnlyList<DynamicRecordFieldItem> EditableStandaloneFields => _dynamicRecordViewModel.StandaloneFields;

    public IReadOnlyList<UltimateManager.Application.Abstractions.DynamicFormTemplatePage> Pages => _dynamicRecordViewModel.Pages;

    public Guid SelectedPageId => _dynamicRecordViewModel.SelectedPageId;

    public void SelectPage(Guid pageId)
    {
        _dynamicRecordViewModel.SelectPage(pageId);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(SelectedPageId));
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        OnPropertyChanged(nameof(HasDynamicBlocks));
        if (_dynamicRecordViewModel.DisplayBlocks.Any(item => item.IsAgendaHistoryList))
            _ = RefreshAgendaHistoryAsync();
    }

    public bool HasDynamicBlocks => _dynamicRecordViewModel.DisplayBlocks.Count > 0;

    public bool IsIdentityEditing => false;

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

    public ObservableCollection<AgendaHistoryPreviewItem> AgendaHistoryPreviewRecords { get; } = [];

    [ObservableProperty] private bool isAgendaHistoryExpanded;
    [ObservableProperty] private bool isAgendaHistoryLoading;
    [ObservableProperty] private int agendaHistoryTotalCount;
    [ObservableProperty] private int agendaHistoryMaxVisibleOccurrences = 3;
    [ObservableProperty] private string agendaHistoryError = string.Empty;

    public bool HasAgendaHistoryRecords => AgendaHistoryTotalCount > 0;
    public bool HasMoreAgendaHistory => AgendaHistoryTotalCount > AgendaHistoryMaxVisibleOccurrences;
    public string AgendaHistoryToggleLabel => IsAgendaHistoryExpanded ? "Réduire" : "Tout afficher";

    public async Task RefreshAgendaHistoryAsync(CancellationToken cancellationToken = default)
    {
        var clientId = CurrentClient?.Id ?? Guid.Empty;
        if (clientId == Guid.Empty || _agendaHistoryPreviewService is null ||
            !_dynamicRecordViewModel.DisplayBlocks.Any(item => item.IsAgendaHistoryList))
            return;

        CancellationTokenSource refreshCts;
        long refreshVersion;
        lock (_agendaHistoryRefreshSync)
        {
            refreshVersion = ++_agendaHistoryRefreshVersion;
            _agendaHistoryRefreshCts?.Cancel();
            refreshCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _agendaHistoryRefreshCts = refreshCts;
        }

        try
        {
            IsAgendaHistoryLoading = true;
            AgendaHistoryError = string.Empty;
            var preview = await _agendaHistoryPreviewService.GetPreviewAsync(
                clientId,
                IsAgendaHistoryExpanded,
                refreshCts.Token);
            if (refreshVersion != Volatile.Read(ref _agendaHistoryRefreshVersion) ||
                CurrentClient?.Id != clientId)
                return;

            AgendaHistoryPreviewRecords.Clear();
            foreach (var item in preview.Items)
                AgendaHistoryPreviewRecords.Add(item);
            AgendaHistoryTotalCount = preview.TotalCount;
            AgendaHistoryMaxVisibleOccurrences = preview.MaxVisibleOccurrences;
            OnPropertyChanged(nameof(HasAgendaHistoryRecords));
            OnPropertyChanged(nameof(HasMoreAgendaHistory));
            OnPropertyChanged(nameof(AgendaHistoryToggleLabel));
        }
        catch (OperationCanceledException) when (refreshCts.IsCancellationRequested)
        {
            // A newer page/client request superseded this preview.
        }
        catch (Exception exception)
        {
            if (refreshVersion == Volatile.Read(ref _agendaHistoryRefreshVersion))
                AgendaHistoryError = exception.Message;
        }
        finally
        {
            lock (_agendaHistoryRefreshSync)
            {
                if (refreshVersion == _agendaHistoryRefreshVersion)
                {
                    IsAgendaHistoryLoading = false;
                    if (ReferenceEquals(_agendaHistoryRefreshCts, refreshCts))
                        _agendaHistoryRefreshCts = null;
                }
            }
            refreshCts.Dispose();
        }
    }

    public async Task ToggleAgendaHistoryExpandedAsync(CancellationToken cancellationToken = default)
    {
        if (!HasMoreAgendaHistory && !IsAgendaHistoryExpanded)
            return;

        IsAgendaHistoryExpanded = !IsAgendaHistoryExpanded;
        await RefreshAgendaHistoryAsync(cancellationToken);
    }

    public async Task LoadAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("Un identifiant de contact est requis.", nameof(id));

        CancellationTokenSource requestCts;
        CancellationTokenSource? previous;
        long requestVersion;
        lock (_loadSync)
        {
            previous = _loadCts;
            requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _loadCts = requestCts;
            requestVersion = ++_loadVersion;
        }
        // The previous request owns and disposes its CTS in its own finally block.
        // Disposing it here races with continuations that still need its Token.
        try { previous?.Cancel(); } catch (ObjectDisposedException) { }

        bool IsCurrentRequest() => requestVersion == Volatile.Read(ref _loadVersion) &&
                                   !requestCts.IsCancellationRequested;

        try
        {
            if (IsCurrentRequest())
                IsLoading = true;

            var client = await _clientService.GetByIdAsync(id, requestCts.Token);
            requestCts.Token.ThrowIfCancellationRequested();
            if (!IsCurrentRequest())
                return;

            if (client is null)
                throw new InvalidOperationException("Le contact demandé n’existe plus.");

            CurrentClient = client;
            LoadEditableClientFields();
            await EnsureDynamicRecordLoadedAsync(requestCts.Token, id);
            requestCts.Token.ThrowIfCancellationRequested();
            if (!IsCurrentRequest())
                return;

            if (_dynamicRecordViewModel.DisplayBlocks.Any(item => item.IsAgendaHistoryList))
                await RefreshAgendaHistoryAsync(requestCts.Token);
            requestCts.Token.ThrowIfCancellationRequested();
            if (!IsCurrentRequest())
                return;

            ObserveDynamicFields();
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(HasDynamicBlocks));
            NotifyComputedProperties();
        }
        catch (OperationCanceledException) when (requestCts.IsCancellationRequested)
        {
            // A newer contact load or caller cancellation superseded this request.
        }
        finally
        {
            lock (_loadSync)
            {
                if (requestVersion == _loadVersion && ReferenceEquals(_loadCts, requestCts))
                    _loadCts = null;
            }
            if (IsCurrentRequest())
                IsLoading = false;
            requestCts.Dispose();
        }
    }

    /// <summary>
    /// Cancels reads owned by the detail page. Persisted writes are deliberately
    /// not cancelled here: an edit already being committed must finish atomically.
    /// </summary>
    public void CancelPendingReads()
    {
        CancellationTokenSource? load;
        CancellationTokenSource? history;
        lock (_loadSync)
        {
            Interlocked.Increment(ref _loadVersion);
            load = _loadCts;
            _loadCts = null;
            IsLoading = false;
        }
        lock (_agendaHistoryRefreshSync)
        {
            Interlocked.Increment(ref _agendaHistoryRefreshVersion);
            history = _agendaHistoryRefreshCts;
            _agendaHistoryRefreshCts = null;
            IsAgendaHistoryLoading = false;
        }

        try { load?.Cancel(); } catch (ObjectDisposedException) { }
        try { history?.Cancel(); } catch (ObjectDisposedException) { }
    }

    public Task BeginEditingAsync()
    {
        if (CurrentClient is null || IsEditing)
        {
            return Task.CompletedTask;
        }

        _editingClientSnapshot = CloneClient(CurrentClient);
        _editingSession.Begin(_dynamicRecordViewModel.CaptureFieldValues());
        _dynamicRecordViewModel.BeginEditing();
        foreach (var block in EditableDynamicBlocks)
        {
            block.IsUnlocked = false;
            foreach (var field in block.Fields)
            {
                field.IsEditing = false;
                field.IsBlockEditing = false;
            }
        }
        IsEditing = true;
        HasPendingChanges = false;
        ObserveDynamicFields();
        AutoSaveStatus = HasPendingChanges ? "Modifications non enregistrées" : string.Empty;
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
        return Task.CompletedTask;
    }

    /// <summary>Adds a block to the selected page and persists it immediately, outside any content editing session.</summary>
    public async Task AddBlockFromMenuAsync(string name, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null) return;
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.AddBlockAsync(name, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            // Leaves the temporary draft: consultation always shows what is persisted.
            await LoadAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    /// <summary>Adds a field from the consultation context menu and commits the structural change immediately.</summary>
    public async Task AddFieldFromMenuAsync(Guid blockDefinitionId, FieldType fieldType, string? label, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (blockDefinitionId == Guid.Empty)
            throw new ArgumentException("Identifiant de bloc invalide.", nameof(blockDefinitionId));

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var target = _dynamicRecordViewModel.DisplayBlocks
                .FirstOrDefault(item => item.BlockDefinitionId == blockDefinitionId && !item.IsStandaloneGroup)
                ?? throw new InvalidOperationException("Le bloc n’existe plus dans cette fiche.");
            if (target.IsSystemRequired)
                throw new InvalidOperationException("Ce bloc système ne peut pas être modifié.");

            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.AddFieldAsync(target, fieldType, label ?? string.Empty, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    public async Task AddFieldToBlockAsync(DynamicRecordBlockItem block, FieldType fieldType, string? label, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (!_dynamicRecordViewModel.IsDraft)
            throw new InvalidOperationException("La structure d’une fiche se modifie depuis l’éditeur de structure.");
        if (!block.IsUnlocked || block.IsStandaloneGroup)
            throw new InvalidOperationException("Activez d’abord la modification de ce bloc.");

        await _dynamicRecordViewModel.AddFieldAsync(block, fieldType, label, cancellationToken);
        var added = block.Fields.LastOrDefault();
        if (added is not null && !added.IsMeetings && !added.IsAgendaHistory)
        {
            added.IsEditing = true;
            added.IsBlockEditing = true;
        }
        ObserveDynamicFields();
        OnPropertyChanged(nameof(EditableDynamicBlocks));
        AutoSaveStatus = "Champ ajouté";
        OnPropertyChanged(nameof(AutoSaveStatus));
    }

    /// <summary>Builds compatible move destinations from stable IDs for the current contact structure.</summary>
    public async Task<IReadOnlyList<MoveContainer>> GetMoveContainersFromMenuAsync(
        StructureElementRef element, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null) throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing) throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(CurrentClient.Id, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);

        var layout = new StructureLayout(_dynamicRecordViewModel.Pages.ToList(),
            _dynamicRecordViewModel.Blocks.ToDictionary(item => item.BlockDefinitionId,
                item => (IReadOnlyList<Guid>)item.Fields.Select(field => field.Id).ToArray()));
        if (StructureMoveOperations.Locate(layout, element) is not { } source)
            throw new InvalidOperationException("L’élément n’existe plus.");

        var pages = layout.Pages.OrderBy(item => item.DisplayOrder).ToList();
        var containers = new List<MoveContainer>();
        foreach (var destination in StructureMoveOperations.GetDestinations(layout, element))
        {
            var candidates = destination.Anchors.SelectMany(anchor => new[]
                {
                    (Label: $"Avant : {DescribeMoveElement(anchor)}", Position: MovePosition.Before, Anchor: (StructureElementRef?)anchor),
                    (Label: $"Après : {DescribeMoveElement(anchor)}", Position: MovePosition.After, Anchor: (StructureElementRef?)anchor)
                }).Append((Label: "À la fin", Position: MovePosition.End, Anchor: null));
            var choices = candidates.Select(candidate => (candidate.Label, Request: new StructureMoveRequest(
                    element, source.PageId, source.BlockId, destination.PageId, destination.BlockId,
                    candidate.Position, candidate.Anchor)))
                .Where(candidate => StructureMoveOperations.Move(layout, candidate.Request).Status == StructureMoveStatus.Moved)
                .Select((candidate, index) => new MoveChoice($"{index + 1}. {candidate.Label}", candidate.Request)).ToArray();
            if (choices.Length == 0) continue;
            var pageIndex = pages.FindIndex(item => item.Id == destination.PageId);
            var label = $"Page {pageIndex + 1} {pages[pageIndex].Title}".TrimEnd();
            if (destination.BlockId is Guid blockId) label += $" › {DescribeMoveElement(StructureElementRef.Block(blockId))}";
            containers.Add(new MoveContainer(label, choices));
        }
        return containers;
    }

    private string DescribeMoveElement(StructureElementRef element)
    {
        var label = element.Kind switch
        {
            StructureElementKind.Block => _dynamicRecordViewModel.Blocks.FirstOrDefault(item => item.BlockDefinitionId == element.Id)?.Name,
            StructureElementKind.Field => _dynamicRecordViewModel.Blocks.SelectMany(item => item.Fields)
                .Concat(_dynamicRecordViewModel.StandaloneFields).FirstOrDefault(item => item.Id == element.Id)?.Label,
            _ => element.ObjectKey
        };
        return string.IsNullOrWhiteSpace(label) ? "(sans nom)" : label;
    }

    /// <summary>Moves one block or field atomically using the shared compatibility rules.</summary>
    public async Task MoveStructureElementFromMenuAsync(StructureMoveRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (CurrentClient is null) throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing) throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        var clientId = CurrentClient.Id;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            var layout = new StructureLayout(_dynamicRecordViewModel.Pages.ToList(),
                _dynamicRecordViewModel.Blocks.ToDictionary(item => item.BlockDefinitionId,
                    item => (IReadOnlyList<Guid>)item.Fields.Select(field => field.Id).ToArray()));
            var result = StructureMoveOperations.Move(layout, request);
            if (result.Status == StructureMoveStatus.Rejected) throw new InvalidOperationException(result.Error);
            if (result.Status == StructureMoveStatus.Unchanged) return;

            await _dynamicRecordViewModel.ApplyStructureActionAsync(async () =>
            {
                if (request.Element.Kind == StructureElementKind.Field && request.DestinationBlockId is Guid targetBlockId)
                {
                    if (request.SourceBlockId is not Guid sourceBlockId)
                        throw new InvalidOperationException("Le champ autonome ne peut pas être déplacé dans un bloc.");
                    var source = _dynamicRecordViewModel.Blocks.First(item => item.BlockDefinitionId == sourceBlockId);
                    var target = _dynamicRecordViewModel.Blocks.First(item => item.BlockDefinitionId == targetBlockId);
                    var field = source.Fields.First(item => item.Id == request.Element.Id);
                    var targetIndex = result.Layout.BlockFieldIds[targetBlockId].ToList().IndexOf(field.Id);
                    if (source == target) await _dynamicRecordViewModel.MoveFieldToIndexAsync(source, field, targetIndex, cancellationToken);
                    else await _dynamicRecordViewModel.MoveFieldToBlockAsync(source, target, field, targetIndex, cancellationToken);
                }
                else _dynamicRecordViewModel.SetPages(result.Layout.Pages, request.DestinationPageId);
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (_dynamicRecordViewModel.Pages.Any(item => item.Id == request.DestinationPageId))
                _dynamicRecordViewModel.SelectPage(request.DestinationPageId);
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    /// <summary>Deletes a field from consultation through an isolated structural transaction.</summary>
    /// <summary>Creates a page in the current contact's private structure and commits it atomically.</summary>
    public async Task AddPageFromMenuAsync(string? title, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");

        var clientId = CurrentClient.Id;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        Guid newPageId = Guid.Empty;

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(() =>
            {
                var pages = _dynamicRecordViewModel.Pages.ToList();
                newPageId = Guid.NewGuid();
                var pageTitle = string.IsNullOrWhiteSpace(title) ? $"Page {pages.Count + 1}" : title.Trim();
                pages.Add(new UltimateManager.Application.Abstractions.DynamicFormTemplatePage(
                    newPageId, pageTitle, pages.Count, []));
                _dynamicRecordViewModel.SetPages(pages, newPageId);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (newPageId != Guid.Empty)
                _dynamicRecordViewModel.SelectPage(newPageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    /// <summary>Renames a page by its stable identifier and commits the change immediately.</summary>
    public async Task RenamePageFromMenuAsync(Guid pageId, string title, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (pageId == Guid.Empty)
            throw new ArgumentException("Identifiant de page invalide.", nameof(pageId));
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Le nom de la page ne peut pas être vide.", nameof(title));

        var clientId = CurrentClient.Id;
        var selectedPageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(() =>
            {
                var pages = _dynamicRecordViewModel.Pages.ToList();
                var index = pages.FindIndex(page => page.Id == pageId);
                if (index < 0)
                    throw new InvalidOperationException("La page n’existe plus.");
                pages[index] = pages[index] with { Title = title.Trim() };
                _dynamicRecordViewModel.SetPages(pages, selectedPageId);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (_dynamicRecordViewModel.Pages.Any(page => page.Id == selectedPageId))
                _dynamicRecordViewModel.SelectPage(selectedPageId);
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
        }
    }

    /// <summary>Deletes a page by ID, preserving its items on the adjacent page.</summary>
    public async Task DeletePageFromMenuAsync(Guid pageId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (pageId == Guid.Empty)
            throw new ArgumentException("Identifiant de page invalide.", nameof(pageId));

        var clientId = CurrentClient.Id;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        var targetPageId = Guid.Empty;

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(() =>
            {
                var result = DynamicFormPageLayoutOperations.DeletePageAndTransferItems(
                    _dynamicRecordViewModel.Pages, pageId);
                targetPageId = result.TargetPageId;
                _dynamicRecordViewModel.SetPages(result.Pages, targetPageId);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (targetPageId != Guid.Empty)
                _dynamicRecordViewModel.SelectPage(targetPageId);
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    /// <summary>Moves a page by a relative offset while preserving its stable identity and contents.</summary>
    public async Task MovePageFromMenuAsync(Guid pageId, int offset, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null || IsEditing)
            throw new InvalidOperationException("Terminez d’abord la modification des valeurs.");
        if (pageId == Guid.Empty || offset == 0) return;

        var clientId = CurrentClient.Id;
        var selectedPageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(() =>
            {
                var updated = DynamicFormPageLayoutOperations.MovePageByOffset(
                    _dynamicRecordViewModel.Pages, pageId, offset);
                if (updated is not null)
                    _dynamicRecordViewModel.SetPages(updated, selectedPageId);
                return Task.CompletedTask;
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (selectedPageId != Guid.Empty)
                _dynamicRecordViewModel.SelectPage(selectedPageId);
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
        }
    }

    /// <summary>Duplicates a page and its compatible business content with fresh IDs.</summary>
    public async Task CopyPageFromMenuAsync(Guid pageId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null || IsEditing)
            throw new InvalidOperationException("Terminez d’abord la modification des valeurs.");
        if (pageId == Guid.Empty)
            throw new ArgumentException("Identifiant de page invalide.", nameof(pageId));

        var clientId = CurrentClient.Id;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        var copiedPageId = Guid.Empty;
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(async () =>
            {
                var sourcePage = _dynamicRecordViewModel.Pages.FirstOrDefault(page => page.Id == pageId)
                    ?? throw new InvalidOperationException("La page n’existe plus.");
                var unsupportedItems = sourcePage.Items.Where(item =>
                    !string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (unsupportedItems.Length > 0)
                    throw new InvalidOperationException(
                        "Cette page contient un élément de liste ou un type non pris en charge. La duplication est annulée pour éviter une copie incomplète.");

                var pages = _dynamicRecordViewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
                copiedPageId = Guid.NewGuid();
                var copiedPage = DynamicFormPageLayoutOperations.CreateDuplicatedPage(
                    sourcePage, copiedPageId, [], sourcePage.DisplayOrder + 1);
                var insertAt = sourcePage.DisplayOrder + 1;
                pages.Insert(insertAt, copiedPage);
                pages = pages.Select((page, index) => page with { DisplayOrder = index }).ToList();
                _dynamicRecordViewModel.SetPages(pages, copiedPageId);

                foreach (var item in sourcePage.Items.OrderBy(item => item.DisplayOrder))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase) && item.BlockId is Guid blockId)
                    {
                        var block = _dynamicRecordViewModel.Blocks.FirstOrDefault(candidate => candidate.BlockDefinitionId == blockId);
                        if (block is null)
                            throw new InvalidOperationException("Un bloc de la page source est introuvable. La duplication est annulée.");
                        if (block.IsStandaloneGroup || block.IsSystemRequired ||
                            block.IsAgendaWidget || block.IsAgendaHistoryList ||
                            block.Fields.Any(field => field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory))
                            throw new InvalidOperationException(
                                $"Le bloc « {block.Name} » contient des éléments système protégés. La duplication est annulée.");
                        await _dynamicRecordViewModel.CopyBlockAsync(block, cancellationToken);
                    }
                    else if (string.Equals(item.Type, "Field", StringComparison.OrdinalIgnoreCase) && item.FieldId is Guid fieldId)
                    {
                        var field = _dynamicRecordViewModel.StandaloneFields.FirstOrDefault(candidate => candidate.Id == fieldId)
                            ?? throw new InvalidOperationException("Un champ autonome de la page source est introuvable. La duplication est annulée.");
                        if (field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory)
                            throw new InvalidOperationException(
                                $"Le champ « {field.Label} » est un élément système protégé. La duplication est annulée.");
                        await _dynamicRecordViewModel.CopyStandaloneFieldAsync(field, cancellationToken);
                    }
                }
            }, cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (copiedPageId != Guid.Empty)
                _dynamicRecordViewModel.SelectPage(copiedPageId);
            OnPropertyChanged(nameof(Pages));
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
        }
    }

    /// <summary>Adds a standalone field to the selected page and persists the structural transaction.</summary>
    public async Task AddStandaloneFieldFromMenuAsync(FieldType fieldType, string? label, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (SelectedPageId == Guid.Empty)
            throw new InvalidOperationException("Sélectionnez d’abord une page.");

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.AddStandaloneFieldAsync(fieldType, label ?? string.Empty, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
        }
    }

    public async Task CopyBlockFromMenuAsync(Guid blockDefinitionId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null || IsEditing)
            throw new InvalidOperationException("Terminez d’abord la modification des valeurs.");
        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var source = _dynamicRecordViewModel.DisplayBlocks.FirstOrDefault(item =>
                item.BlockDefinitionId == blockDefinitionId && !item.IsStandaloneGroup)
                ?? throw new InvalidOperationException("Le bloc n’existe plus.");
            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.CopyBlockAsync(source, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
            OnPropertyChanged(nameof(Pages));
        }
    }

    public async Task CopyStandaloneFieldFromMenuAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null || IsEditing)
            throw new InvalidOperationException("Terminez d’abord la modification des valeurs.");
        if (fieldId == Guid.Empty)
            throw new ArgumentException("Identifiant de champ invalide.", nameof(fieldId));

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var field = _dynamicRecordViewModel.StandaloneFields.FirstOrDefault(item => item.Id == fieldId)
                ?? throw new InvalidOperationException("Le champ autonome n’existe plus.");
            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.CopyStandaloneFieldAsync(field, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
            OnPropertyChanged(nameof(Pages));
        }
    }

    public async Task CopyFieldFromMenuAsync(Guid blockDefinitionId, Guid fieldId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null || IsEditing)
            throw new InvalidOperationException("Terminez d’abord la modification des valeurs.");
        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");
        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var block = _dynamicRecordViewModel.DisplayBlocks.FirstOrDefault(item =>
                item.BlockDefinitionId == blockDefinitionId && !item.IsStandaloneGroup)
                ?? throw new InvalidOperationException("Le bloc n’existe plus.");
            var field = block.Fields.FirstOrDefault(item => item.Id == fieldId)
                ?? throw new InvalidOperationException("Le champ n’existe plus.");
            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.CopyFieldAsync(block, field, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
        }
    }

    public async Task DeleteBlockFromMenuAsync(Guid blockDefinitionId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (blockDefinitionId == Guid.Empty)
            throw new ArgumentException("Identifiant de bloc invalide.", nameof(blockDefinitionId));

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var block = _dynamicRecordViewModel.DisplayBlocks
                .FirstOrDefault(item => item.BlockDefinitionId == blockDefinitionId && !item.IsStandaloneGroup)
                ?? throw new InvalidOperationException("Le bloc n’existe plus dans cette fiche.");
            if (block.IsSystemRequired || block.IsAgendaWidget || block.IsAgendaHistoryList)
                throw new InvalidOperationException("Ce bloc système est protégé.");

            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.DeleteBlockAsync(block, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
            OnPropertyChanged(nameof(EditableStandaloneFields));
        }
    }

    public async Task DeleteStandaloneFieldFromMenuAsync(Guid fieldId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (fieldId == Guid.Empty)
            throw new ArgumentException("Identifiant de champ invalide.", nameof(fieldId));

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var field = _dynamicRecordViewModel.StandaloneFields.FirstOrDefault(item => item.Id == fieldId)
                ?? throw new InvalidOperationException("Le champ autonome n’existe plus.");
            if (field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory)
                throw new InvalidOperationException("Ce champ système est protégé.");

            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.DeleteStandaloneFieldAsync(field, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            if (_dynamicRecordViewModel.Pages.Any(page => page.Id == pageId))
                _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableStandaloneFields));
            OnPropertyChanged(nameof(Pages));
        }
    }

    public async Task DeleteFieldFromMenuAsync(Guid blockDefinitionId, Guid fieldId, CancellationToken cancellationToken = default)
    {
        if (CurrentClient is null)
            throw new InvalidOperationException("La fiche n’est pas chargée.");
        if (IsEditing)
            throw new InvalidOperationException("Enregistrez ou annulez les valeurs avant de modifier la structure.");
        if (blockDefinitionId == Guid.Empty || fieldId == Guid.Empty)
            throw new ArgumentException("Identifiant de bloc ou de champ invalide.");

        var clientId = CurrentClient.Id;
        var pageId = SelectedPageId;
        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken)
            ?? throw new InvalidOperationException("La fiche est introuvable.");
        var template = await _dynamicFormService.GetTemplateAsync(record.Record.TemplateId, cancellationToken)
            ?? throw new InvalidOperationException("La structure de la fiche est introuvable.");

        try
        {
            await _dynamicRecordViewModel.LoadStructureDraftAsync(record, template, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            var block = _dynamicRecordViewModel.DisplayBlocks
                .FirstOrDefault(item => item.BlockDefinitionId == blockDefinitionId && !item.IsStandaloneGroup)
                ?? throw new InvalidOperationException("Le bloc n’existe plus dans cette fiche.");
            if (block.IsSystemRequired || block.IsAgendaWidget || block.IsAgendaHistoryList)
                throw new InvalidOperationException("Ce bloc système est protégé.");
            var field = block.Fields.FirstOrDefault(item => item.Id == fieldId)
                ?? throw new InvalidOperationException("Le champ n’existe plus dans ce bloc.");
            if (field.IsAgendaHistory || field.IsLegacyAgendaField)
                throw new InvalidOperationException("Ce champ système est protégé.");

            await _dynamicRecordViewModel.ApplyStructureActionAsync(
                async () => { await _dynamicRecordViewModel.DeleteFieldAsync(block, field, cancellationToken); },
                cancellationToken);
        }
        finally
        {
            await LoadAsync(clientId, cancellationToken);
            _dynamicRecordViewModel.SelectPage(pageId);
            OnPropertyChanged(nameof(SelectedPageId));
            OnPropertyChanged(nameof(EditableDynamicBlocks));
        }
    }

    public async Task DeleteFieldFromBlockAsync(DynamicRecordBlockItem block, DynamicRecordFieldItem field, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(field);
        if (!_dynamicRecordViewModel.IsDraft)
            throw new InvalidOperationException("La structure d’une fiche se modifie depuis l’éditeur de structure.");
        if (!block.IsUnlocked || !block.Fields.Contains(field))
            throw new InvalidOperationException("Ce champ ne peut pas être supprimé dans l’état actuel.");

        await _dynamicRecordViewModel.DeleteFieldAsync(block, field, cancellationToken);
        ObserveDynamicFields();
        OnPropertyChanged(nameof(EditableDynamicBlocks));
    }

    public async Task ToggleBlockLockAsync(DynamicRecordBlockItem block, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(block);

        if (!IsEditing)
            await BeginEditingAsync();

        var unlocked = !block.IsUnlocked;
        _editingSession.SetGroupUnlocked(
            block.BlockDefinitionId,
            block.Fields.Select(field => field.Id),
            unlocked);
        block.IsUnlocked = unlocked;
        foreach (var field in block.Fields)
        {
            field.IsEditing = unlocked;
            field.IsBlockEditing = unlocked;
        }
        AutoSaveStatus = "Modifications en cours…";
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
    }

    partial void OnIdentityChanged(string value) => MarkPendingChanges();
    partial void OnTagsTextChanged(string value) => MarkPendingChanges();
    partial void OnPhoneNumberChanged(string value) => MarkPendingChanges();
    partial void OnEmailChanged(string value) => MarkPendingChanges();
    partial void OnAddressChanged(string value) => MarkPendingChanges();
    partial void OnPostalCodeChanged(string value) => MarkPendingChanges();
    partial void OnCityChanged(string value) => MarkPendingChanges();
    partial void OnCountryChanged(string value) => MarkPendingChanges();
    partial void OnCommentChanged(string value) => MarkPendingChanges();
    partial void OnLatitudeChanged(string value) => MarkPendingChanges();
    partial void OnLongitudeChanged(string value) => MarkPendingChanges();

    private void ObserveDynamicFields()
    {
        foreach (var field in _observedFields)
            field.PropertyChanged -= OnDynamicFieldPropertyChanged;
        _observedFields.Clear();
        var fields = EditableDynamicBlocks
            .SelectMany(block => block.Fields)
            .Concat(EditableStandaloneFields);

        foreach (var field in fields.Distinct())
        {
            _observedFields.Add(field);
            field.PropertyChanged += OnDynamicFieldPropertyChanged;
        }
    }

    private void OnDynamicFieldPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (IsEditing && sender is DynamicRecordFieldItem field && field.IsEditing &&
            e.PropertyName is not null && AutoSaveProperties.Contains(e.PropertyName))
            MarkPendingChanges();
    }

    private void MarkPendingChanges()
    {
        if (!IsEditing || CurrentClient is null || _isRestoringSession) return;
        AutoSaveStatus = RefreshPendingChangesState() ? "Modifications non enregistrées" : string.Empty;
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
    }
    private bool HasCoreClientChanges()
    {
        if (CurrentClient is null || _editingClientSnapshot is null)
            return false;

        var baseline = _editingClientSnapshot;
        var latitudeChanged = !double.TryParse(
            Latitude, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var latitude)
            ? baseline.Latitude is not null
            : baseline.Latitude != latitude;
        var longitudeChanged = !double.TryParse(
            Longitude, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var longitude)
            ? baseline.Longitude is not null
            : baseline.Longitude != longitude;

        return !string.Equals(Identity.Trim(), baseline.FullName, StringComparison.Ordinal) ||
               !string.Equals(TagsText, string.Join(", ", ParseTags(baseline.TagsJson)), StringComparison.Ordinal) ||
               !string.Equals(PhoneNumber.Trim(), baseline.PhoneNumber, StringComparison.Ordinal) ||
               !string.Equals(Email.Trim(), baseline.Email ?? string.Empty, StringComparison.Ordinal) ||
               !string.Equals(Address.Trim(), baseline.Address, StringComparison.Ordinal) ||
               !string.Equals(PostalCode.Trim(), baseline.PostalCode, StringComparison.Ordinal) ||
               !string.Equals(City.Trim(), baseline.City, StringComparison.Ordinal) ||
               !string.Equals(Country.Trim(), baseline.Country, StringComparison.Ordinal) ||
               !string.Equals(Comment.Trim(), baseline.Comment, StringComparison.Ordinal) ||
               latitudeChanged || longitudeChanged;
    }

    // Only reached from the explicit Save action. The client is edited on a copy so a
    // failed write leaves both the loaded contact and the draft untouched.
    private async Task PersistDraftAsync(CancellationToken cancellationToken)
    {
        await _saveGate.WaitAsync(cancellationToken);
        try
        {
            ValidationError = _dynamicRecordViewModel.ValidateFieldValues();
            if (!string.IsNullOrWhiteSpace(ValidationError))
                throw new InvalidOperationException(ValidationError);
            var recordId = _dynamicRecordViewModel.RecordId;
            if (recordId == Guid.Empty || _dynamicRecordViewModel.IsDraft)
                throw new InvalidOperationException("La fiche n’est pas encore persistée.");
            var client = CloneClient(CurrentClient!);
            ApplyEditableClientFields(client);
            await _detailsPersistenceService.SaveAsync(
                client, recordId, _dynamicRecordViewModel.CaptureFieldValues(), cancellationToken);
            CurrentClient = client;
            AutoSaveStatus = "Enregistré";
            OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
        }
        finally
        {
            _saveGate.Release();
        }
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
        if (CurrentClient is null || !IsEditing || IsSaving) return false;
        IsSaving = true;
        try
        {
            if (RefreshPendingChangesState())
                await PersistDraftAsync(cancellationToken);
            _dynamicRecordViewModel.EndEditing();
            foreach (var block in EditableDynamicBlocks)
                block.IsUnlocked = false;
            IsEditing = false;
            HasPendingChanges = false;
            _editingSession.Complete();
            ClearEditingSnapshot();
            NotifyComputedProperties();
            return true;
        }
        finally { IsSaving = false; }
    }

    /// <summary>
    /// Re-evaluates actual content differences against the editing baseline.
    /// Unlocking a block is an editing affordance, not a data modification.
    /// </summary>
    public bool RefreshPendingChangesState()
    {
        if (!IsEditing || CurrentClient is null)
        {
            HasPendingChanges = false;
            return false;
        }

        var dynamicFieldsChanged = _editingSession.RefreshDirty(_dynamicRecordViewModel.CaptureFieldValues());
        HasPendingChanges = dynamicFieldsChanged || HasCoreClientChanges();
        return HasPendingChanges;
    }

    /// <summary>Ends a clean editing session without writing unchanged data to SQLite.</summary>
    public void EndEditingWithoutChanges()
    {
        if (!IsEditing || RefreshPendingChangesState())
            throw new InvalidOperationException("La session contient des modifications.");

        _dynamicRecordViewModel.EndEditing();
        foreach (var block in EditableDynamicBlocks)
        {
            block.IsUnlocked = false;
            foreach (var field in block.Fields)
            {
                field.IsEditing = false;
                field.IsBlockEditing = false;
            }
        }

        _editingSession.Complete();
        ClearEditingSnapshot();
        IsEditing = false;
        HasPendingChanges = false;
        AutoSaveStatus = string.Empty;
        OnPropertyChanged(nameof(AutoSaveStatus));
        OnPropertyChanged(nameof(HasAutoSaveError));
        NotifyComputedProperties();
    }

    /// <summary>Discards the draft in memory. Nothing is written to SQLite.</summary>
    public Task CancelEditingAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (CurrentClient is null || !IsEditing)
            return Task.CompletedTask;

        var clientSnapshot = _editingClientSnapshot
            ?? throw new InvalidOperationException("L’état initial de la session d’édition est indisponible.");
        _isRestoringSession = true;
        try
        {
            CurrentClient = CloneClient(clientSnapshot);
            LoadEditableClientFields();
            _dynamicRecordViewModel.RestoreFieldValues(_editingSession.GetValuesToRestore());
            _dynamicRecordViewModel.EndEditing();
            foreach (var block in EditableDynamicBlocks)
            {
                block.IsUnlocked = false;
                foreach (var field in block.Fields)
                {
                    field.IsEditing = false;
                    field.IsBlockEditing = false;
                }
            }

            IsEditing = false;
            HasPendingChanges = false;
            _editingSession.Complete();
            ClearEditingSnapshot();
            AutoSaveStatus = "Modifications annulées";
            OnPropertyChanged(nameof(AutoSaveStatus));
            OnPropertyChanged(nameof(HasAutoSaveError));
            NotifyComputedProperties();
        }
        finally
        {
            _isRestoringSession = false;
        }

        return Task.CompletedTask;
    }
    private static Client CloneClient(Client source) => new()
    {
        Id = source.Id,
        WorkspaceId = source.WorkspaceId,
        Identity = source.Identity,
        FirstName = source.FirstName,
        LastName = source.LastName,
        TagsJson = source.TagsJson,
        PhoneNumber = source.PhoneNumber,
        Email = source.Email,
        Address = source.Address,
        PostalCode = source.PostalCode,
        City = source.City,
        Country = source.Country,
        Latitude = source.Latitude,
        Longitude = source.Longitude,
        Comment = source.Comment,
        CreatedAt = source.CreatedAt,
        UpdatedAt = source.UpdatedAt
    };

    private void ClearEditingSnapshot()
    {
        _editingClientSnapshot = null;
    }

    public Task CallDynamicFieldAsync(DynamicRecordFieldItem field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!field.IsPhone || string.IsNullOrWhiteSpace(field.PhoneNumber))
            return Task.CompletedTask;

        var number = $"{field.CountryCode}{field.PhoneNumber}".Replace(" ", string.Empty);
        return Launcher.Default.OpenAsync($"tel:{number}");
    }

    public Task OpenWhatsAppChatAsync(DynamicRecordFieldItem field) =>
        OpenWhatsAppConversationAsync(field);

    public Task SendSmsAsync(DynamicRecordFieldItem field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!field.IsPhone || string.IsNullOrWhiteSpace(field.PhoneNumber))
            return Task.CompletedTask;

        var rawNumber = $"{field.CountryCode}{field.PhoneNumber}";
        var number = new string(rawNumber.Where(character => char.IsDigit(character) || character == '+').ToArray());
        if (number.Count(character => character == '+') > 1 ||
            (number.Contains('+') && !number.StartsWith("+", StringComparison.Ordinal)))
            throw new InvalidOperationException("Le numéro de téléphone est invalide.");

        return Launcher.Default.OpenAsync($"sms:{number}");
    }

    private static Task OpenWhatsAppConversationAsync(DynamicRecordFieldItem field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (!field.IsPhone || string.IsNullOrWhiteSpace(field.PhoneNumber))
            return Task.CompletedTask;

        var countryCode = field.CountryCode?.Trim() ?? string.Empty;
        var phoneNumber = field.PhoneNumber.Trim();
        string number;

        // A phone number already entered in international form takes precedence.
        if (phoneNumber.StartsWith("+", StringComparison.Ordinal) ||
            phoneNumber.StartsWith("00", StringComparison.Ordinal))
        {
            number = new string(phoneNumber.Where(char.IsDigit).ToArray());
            if (number.StartsWith("00", StringComparison.Ordinal))
                number = number[2..];
        }
        else
        {
            if (!countryCode.StartsWith("+", StringComparison.Ordinal) &&
                !countryCode.StartsWith("00", StringComparison.Ordinal))
                throw new InvalidOperationException(
                    "Renseignez l’indicatif international (par exemple +33) pour ouvrir WhatsApp.");

            var countryDigits = new string(countryCode.Where(char.IsDigit).ToArray());
            if (countryDigits.StartsWith("00", StringComparison.Ordinal))
                countryDigits = countryDigits[2..];

            var nationalDigits = new string(phoneNumber.Where(char.IsDigit).ToArray());
            // Remove the domestic trunk prefix when combining an international country code
            // with a nationally formatted number (e.g. +33 and 06... -> 336...).
            if (nationalDigits.StartsWith("0", StringComparison.Ordinal))
                nationalDigits = nationalDigits[1..];

            number = countryDigits + nationalDigits;
        }

        if (number.Length < 7 || number.Length > 15 || number[0] == '0')
            throw new InvalidOperationException(
                "Le numéro international semble incomplet ou invalide. Vérifiez l’indicatif et le numéro.");

        return Launcher.Default.OpenAsync($"https://wa.me/{number}");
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

    private async Task EnsureDynamicRecordLoadedAsync(
        CancellationToken cancellationToken = default,
        Guid? requestedClientId = null)
    {
        var clientId = requestedClientId ?? CurrentClient?.Id ?? Guid.Empty;
        if (clientId == Guid.Empty)
            return;

        var record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (record is null)
        {
            await _dynamicFormService.EnsureClientTemplateAsync(clientId, Guid.Empty, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            record = await _dynamicFormService.GetRecordForExternalEntityAsync(clientId, cancellationToken);
        }

        if (record is null)
            return;

        await _dynamicRecordViewModel.LoadAsync(record, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (requestedClientId is null || CurrentClient?.Id == clientId)
        {
            OnPropertyChanged(nameof(TemplateName));
            OnPropertyChanged(nameof(TemplateId));
        }
    }
}

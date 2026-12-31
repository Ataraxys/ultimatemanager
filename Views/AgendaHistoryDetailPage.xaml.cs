using UltimateManager.ViewModels;
using UltimateManager.Services;
using System.ComponentModel;

namespace UltimateManager.Views;

public partial class AgendaHistoryDetailPage : ContentPage, IQueryAttributable
{
    private bool _isEditing = false;
    private AgendaHistoryDisplayCell? _summaryCell;
    public bool IsSummaryUnlocked => _summaryCell?.IsUnlocked == true;

    private void SetSummaryUnlocked(bool value)
    {
        if (_summaryCell is null || _summaryCell.IsUnlocked == value) return;
        _summaryCell.IsUnlocked = value;
        OnPropertyChanged(nameof(IsSummaryUnlocked));
    }

    private bool _isDirty;
    private string _statusText = string.Empty;
    private readonly RecordEditingSession _editingSession = new();
    private readonly DebouncedAsyncOperation _autoSave = new();
    private long _changeVersion;
    private bool _hasUnsavedChanges;
    private bool _hasPersistedSessionChanges;
    private bool _isRestoringSession;
 
    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (_isEditing == value) return;
            _isEditing = value;
            OnPropertyChanged();
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (_isDirty == value) return;
            _isDirty = value;
            OnPropertyChanged();
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText == value) return;
            _statusText = value;
            OnPropertyChanged();
        }
    }

    // Capture a stable baseline for the current editing session and observe every
    // editable cell so the shared save bar follows actual user changes.
    private IEnumerable<KeyValuePair<Guid, string>> CaptureSessionValues()
    {
        if (_item is null) return [];

        // Block fields are the canonical dynamic values. DisplayCells are list
        // projections and must not participate in identity or dirty tracking.
        // Duplicate IDs among actual fields are an invariant violation.
        var values = _item.Blocks.SelectMany(block => block.Fields)
            .Select(cell => new KeyValuePair<Guid, string>(
                cell.FieldDefinitionId, cell.Value ?? string.Empty))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

        // These properties are legacy/editor projections for dedicated fields.
        // Overlay only their known stable IDs, never labels.
        if (_item.ReportFieldId != Guid.Empty)
            values[_item.ReportFieldId] = _item.Report ?? string.Empty;
        if (_item.CommentsFieldId != Guid.Empty && !values.ContainsKey(_item.CommentsFieldId))
            values[_item.CommentsFieldId] = _item.Comments ?? string.Empty;
        if (_item.UrlFieldId != Guid.Empty && !values.ContainsKey(_item.UrlFieldId))
            values[_item.UrlFieldId] = _item.Url ?? string.Empty;
        return values;
    }

    private void CaptureOriginalValues()
    {
        if (_item is null || _editingSession.IsActive) return;
        var cells = _item.Blocks.SelectMany(block => block.Fields)
            .Concat(_item.DisplayCells).Distinct().ToList();
        foreach (var cell in cells)
        {
            cell.PropertyChanged -= OnAppointmentCellPropertyChanged;
            cell.PropertyChanged += OnAppointmentCellPropertyChanged;
        }
        _item.PropertyChanged -= OnAppointmentPropertyChanged;
        _item.PropertyChanged += OnAppointmentPropertyChanged;
        _editingSession.Begin(CaptureSessionValues());
        _changeVersion = 0;
        _hasUnsavedChanges = false;
        _hasPersistedSessionChanges = false;
        IsDirty = false;
    }

    private void OnAppointmentCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AgendaHistoryDisplayCell.Value))
        {
            if (sender is AgendaHistoryDisplayCell cell &&
                _item is not null &&
                cell.FieldDefinitionId == _item.ReportFieldId)
                _item.Report = cell.Value ?? string.Empty;
            RefreshDirtyState();
        }
    }

    private void OnAppointmentPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AgendaHistoryRecordItem.Report)
            or nameof(AgendaHistoryRecordItem.Comments)
            or nameof(AgendaHistoryRecordItem.Url))
            RefreshDirtyState();
    }

    private void RefreshDirtyState()
    {
        if (_item is null)
            return;

        if (_isRestoringSession)
            return;

        IsDirty = _editingSession.RefreshDirty(CaptureSessionValues());
        if ((IsDirty || _hasPersistedSessionChanges) && IsEditing)
        {
            Interlocked.Increment(ref _changeVersion);
            _hasUnsavedChanges = true;
            StatusText = IsDirty ? "Modifications en attente" : "Enregistrement…";
            ScheduleAutoSave();
        }
        else if (!IsDirty)
        {
            _autoSave.Cancel();
            _hasUnsavedChanges = false;
            if (IsEditing)
                StatusText = "Modifications annulées";
        }
    }

    private void ScheduleAutoSave()
    {
        _ = _autoSave.ScheduleAsync(async token =>
        {
            var version = Volatile.Read(ref _changeVersion);
            try
            {
                if (_item is null)
                    return;

                StatusText = "Enregistrement…";
                await _viewModel.SaveDetailsAsync(_item, token);
                if (version == Volatile.Read(ref _changeVersion))
                {
                    _hasUnsavedChanges = false;
                    _hasPersistedSessionChanges = IsDirty;
                    StatusText = "Enregistré";
                }
                else
                {
                    _hasUnsavedChanges = true;
                    ScheduleAutoSave();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // A newer edit, explicit save or rollback superseded this save.
            }
            catch (Exception exception)
            {
                _hasUnsavedChanges = true;
                StatusText = $"Échec de sauvegarde — {exception.Message}";
            }
        }, TimeSpan.FromMilliseconds(650));
    }

    private async Task FlushAutoSaveAsync(CancellationToken cancellationToken = default)
    {
        await _autoSave.CancelAsync();
        if (_hasUnsavedChanges && _item is not null)
        {
            await _viewModel.SaveDetailsAsync(_item, cancellationToken);
            _hasUnsavedChanges = false;
            _hasPersistedSessionChanges = IsDirty;
            StatusText = "Enregistré";
        }
    }

    private void OnEditModeClicked(object? sender, EventArgs e)
    {
        CaptureOriginalValues();
        IsEditing = true;
        SetSummaryUnlocked(false);
        StatusText = "Modifications en cours…";
    }

    private void OnToggleSummaryLockClicked(object? sender, EventArgs e)
    {
        if (_item is null || _summaryCell is null || _item.ReportFieldId == Guid.Empty)
            return;

        if (!IsSummaryUnlocked && !IsEditing)
        {
            CaptureOriginalValues();
            IsEditing = true;
            StatusText = "Modifications en cours…";
        }

        SetSummaryUnlocked(!IsSummaryUnlocked);
        if (_item.ReportFieldId != Guid.Empty)
            _editingSession.SetUnlocked(_item.ReportFieldId, IsSummaryUnlocked);
        if (!IsSummaryUnlocked && !_item!.Blocks.Any(block => block.IsUnlocked))
        {
            RefreshDirtyState();
            if (!IsDirty)
            {
                IsEditing = false;
                StatusText = string.Empty;
            }
            else
            {
                StatusText = "Modifications en attente";
            }
        }
    }

    private void OnToggleBlockLockClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryBlockItem block })
            return;

        if (!block.IsUnlocked && !IsEditing)
        {
            CaptureOriginalValues();
            IsEditing = true;
            StatusText = "Modifications en cours…";
        }

        block.IsUnlocked = !block.IsUnlocked;
        foreach (var field in block.Fields)
            field.IsUnlocked = block.IsUnlocked;
        var fieldIds = block.Fields.Select(field => field.FieldDefinitionId).ToArray();
        if (block.BlockDefinitionId is Guid blockDefinitionId)
            _editingSession.SetGroupUnlocked(blockDefinitionId, fieldIds, block.IsUnlocked);
        else
            _editingSession.SetUnlocked(fieldIds, block.IsUnlocked);

        // Summary has an independent lock and is never changed by block locks.

        // Closing the last lock without changing data must return to read-only
        // immediately; a real pending edit keeps the save/cancel bar available.
        if (!block.IsUnlocked && !IsSummaryUnlocked && !_item!.Blocks.Any(item => item.IsUnlocked))
        {
            RefreshDirtyState();
            if (!IsDirty)
            {
                IsEditing = false;
                StatusText = string.Empty;
            }
            else
            {
                StatusText = "Modifications en attente";
            }
        }
    }

    private readonly AgendaHistoryViewModel _viewModel;
    private AgendaHistoryRecordItem? _item;
    private Guid _contactId;
    private Guid _recordId;
    private bool _isLoaded;
    private bool _isNavigatingToChildPage;
    private bool _isHandlingLeave;
    private readonly Func<ClientEditPage> _clientEditPageFactory;

    public AgendaHistoryDetailPage(AgendaHistoryViewModel viewModel, Func<ClientEditPage> clientEditPageFactory)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _clientEditPageFactory = clientEditPageFactory ?? throw new ArgumentNullException(nameof(clientEditPageFactory));
    }

    public AgendaHistoryDetailPage(AgendaHistoryViewModel viewModel, AgendaHistoryRecordItem item,
        Func<ClientEditPage> clientEditPageFactory) : this(viewModel, clientEditPageFactory)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _summaryCell = FindSummaryCell(item);
        BindingContext = item;
        _isLoaded = true;
        CaptureOriginalValues();
    }

    private static AgendaHistoryDisplayCell? FindSummaryCell(AgendaHistoryRecordItem item) =>
        item.Blocks.SelectMany(block => block.Fields)
            .FirstOrDefault(field => field.FieldDefinitionId == item.ReportFieldId);

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _contactId = query.TryGetValue("contactId", out var contactValue) &&
            Guid.TryParse(contactValue?.ToString(), out var contactId) ? contactId : Guid.Empty;
        _recordId = query.TryGetValue("recordId", out var recordValue) &&
            Guid.TryParse(recordValue?.ToString(), out var recordId) ? recordId : Guid.Empty;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isNavigatingToChildPage = false;
        if (Shell.Current is { } shell)
        {
            shell.Navigating -= OnShellNavigating;
            shell.Navigating += OnShellNavigating;
        }
        if (_isLoaded || _contactId == Guid.Empty || _recordId == Guid.Empty) return;
        try
        {
            await _viewModel.LoadAsync(_contactId);
            _item = _viewModel.Records.FirstOrDefault(record => record.RecordId == _recordId);
            if (_item is null)
            {
                await DisplayAlertAsync("Rendez-vous introuvable", "Ce rendez-vous n’est plus disponible.", "OK");
                await Shell.Current.GoToAsync("..");
                return;
            }
            _summaryCell = FindSummaryCell(_item);
            BindingContext = _item;
            _isLoaded = true;
            CaptureOriginalValues();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
            await Shell.Current.GoToAsync("..");
        }
    }

    protected override void OnDisappearing()
    {
        if (Shell.Current is { } shell)
            shell.Navigating -= OnShellNavigating;
        base.OnDisappearing();
    }

    private async void OnEditStructureClicked(object? sender, EventArgs e)
    {
        if (_item is null)
        {
            await DisplayAlertAsync("Rendez-vous indisponible", "La fiche du rendez-vous n’est pas encore chargée.", "OK");
            return;
        }

        if (_viewModel.RecordTemplateId == Guid.Empty)
        {
            await DisplayAlertAsync("Modèle indisponible", "Le modèle de fiche du rendez-vous n’a pas été chargé. Fermez puis rouvrez le rendez-vous.", "OK");
            return;
        }

        ClientEditPage? editorPage = null;
        var editorWasPushed = false;
        var loadTimer = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            // Resolve and map persisted data before constructing/navigating to the
            // large dynamic editor. This keeps SQLite/catalog latency separate from
            // the editor's first layout and avoids overlapping page lifecycle work.
            var context = await _viewModel.GetRecordEditorContextAsync(_item.RecordId);
            System.Diagnostics.Debug.WriteLine(
                $"AgendaHistory.EditorContextReady; ElapsedMs={loadTimer.ElapsedMilliseconds}; Blocks={context.Template.Blocks.Count}; Fields={context.Template.Blocks.Sum(block => block.Fields.Count) + context.Template.StandaloneFields.Count}; RecordBlocks={context.Record.Blocks.Count}");

            // Reuse the exact ClientEditPage interaction surface: same floating add,
            // action bar, page tabs, drag coordinator, locks, undo/redo and save pipeline.
            editorPage = _clientEditPageFactory();
            editorPage.PrepareExternalRecordLoad();
            _isNavigatingToChildPage = true;
            await Navigation.PushAsync(editorPage);
            editorWasPushed = true;

            var materializationTimer = System.Diagnostics.Stopwatch.StartNew();
            await editorPage.LoadExternalRecordAsync(context.Record, context.Template, context.RequiredBlockId);
            System.Diagnostics.Debug.WriteLine(
                $"AgendaHistory.EditorMaterialized; ElapsedMs={materializationTimer.ElapsedMilliseconds}; TotalElapsedMs={loadTimer.ElapsedMilliseconds}");
        }
        catch (Exception exception)
        {
            _isNavigatingToChildPage = false;
            if (editorWasPushed)
                await Navigation.PopAsync();
            await DisplayAlertAsync("Modification de la structure impossible", exception.Message, "OK");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        try
        {
            await SaveCurrentChangesAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    protected override bool OnBackButtonPressed()
    {
        if (_isNavigatingToChildPage || (!IsEditing && !IsDirty))
            return base.OnBackButtonPressed();

        _ = HandleLeaveAsync();
        return true;
    }

    private async void OnCloseClicked(object? sender, EventArgs e) =>
        await HandleLeaveAsync();

    private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs args)
    {
        if (_isHandlingLeave || _isNavigatingToChildPage || !args.CanCancel ||
            args.Source is not (ShellNavigationSource.Pop or ShellNavigationSource.PopToRoot) ||
            (!IsDirty && !IsEditing))
            return;

        var target = args.Target;
        var deferral = args.GetDeferral();
        args.Cancel();
        var shouldNavigate = false;
        _isHandlingLeave = true;
        try
        {
            shouldNavigate = await ResolveLeaveChoiceAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(
                "Impossible de quitter",
                $"Les modifications sont toujours présentes. {exception.Message}",
                "OK");
        }
        finally
        {
            deferral.Complete();
            _isHandlingLeave = false;
        }

        if (shouldNavigate)
        {
            try { await Shell.Current.GoToAsync(target); }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Navigation impossible", exception.Message, "OK");
            }
        }
    }

    private async Task HandleLeaveAsync()
    {
        if (_isHandlingLeave)
            return;

        _isHandlingLeave = true;
        try
        {
            if (await ResolveLeaveChoiceAsync())
                await Shell.Current.GoToAsync("..");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync(
                "Impossible de quitter",
                $"Les modifications sont toujours présentes. {exception.Message}",
                "OK");
        }
        finally
        {
            _isHandlingLeave = false;
        }
    }

    private async Task<bool> ResolveLeaveChoiceAsync()
    {
        if (IsDirty)
        {
            var choice = await DisplayActionSheetAsync(
                "Modifications non enregistrées",
                "Rester",
                null,
                "Enregistrer",
                "Abandonner");
            if (choice == "Rester" || string.IsNullOrWhiteSpace(choice))
                return false;

            if (choice == "Enregistrer")
                await SaveCurrentChangesAsync();
            else if (choice == "Abandonner")
                await DiscardEditingChangesAsync();
            else
                return false;
        }
        else if (IsEditing)
        {
            await DiscardEditingChangesAsync();
        }

        return true;
    }

    private async Task SaveCurrentChangesAsync()
    {
        if (_item is null)
            throw new InvalidOperationException("Le rendez-vous n’est pas chargé.");

        await FlushAutoSaveAsync();
        if (_hasUnsavedChanges)
            await _viewModel.SaveDetailsAsync(_item);
        foreach (var block in _item.Blocks)
        {
            block.IsUnlocked = false;
            foreach (var field in block.Fields) field.IsUnlocked = false;
        }
        SetSummaryUnlocked(false);
        _editingSession.Complete();
        _hasUnsavedChanges = false;
        IsDirty = false;
        StatusText = "Modification sauvegardée";
        IsEditing = false;
    }

    private async Task DiscardEditingChangesAsync()
    {
        if (_item is null || !_editingSession.IsActive)
            return;

        await _autoSave.CancelAsync();
        _isRestoringSession = true;
        try
        {
            _editingSession.RestoreValues((id, value) =>
            {
                foreach (var cell in _item.Blocks.SelectMany(block => block.Fields)
                             .Concat(_item.DisplayCells)
                             .Where(cell => cell.FieldDefinitionId == id))
                    cell.Value = value;

                if (id == _item.ReportFieldId) _item.Report = value;
                if (id == _item.CommentsFieldId) _item.Comments = value;
                if (id == _item.UrlFieldId) _item.Url = value;
            });
        }
        finally
        {
            _isRestoringSession = false;
        }

        // Intermediate autosaves may already be durable. Cancel therefore
        // writes the session baseline back rather than only changing the UI.
        // A previous autosave may have persisted an intermediate value. If the
        // user then returns the UI to its baseline, IsDirty and _hasUnsavedChanges
        // become false even though SQLite still contains that intermediate value.
        // The persisted-session flag is therefore part of the rollback condition.
        if (IsDirty || _hasUnsavedChanges || _hasPersistedSessionChanges)
            await _viewModel.SaveDetailsAsync(_item, CancellationToken.None, validateRequired: false);

        _editingSession.SetUnlocked(_editingSession.UnlockedElementIds.ToArray(), false);
        foreach (var block in _item.Blocks)
        {
            block.IsUnlocked = false;
            foreach (var field in block.Fields) field.IsUnlocked = false;
        }
        SetSummaryUnlocked(false);
        _editingSession.Complete();
        _hasUnsavedChanges = false;
        _hasPersistedSessionChanges = false;
        IsDirty = false;
        StatusText = "Modifications annulées";
        IsEditing = false;
    }

    private async void OnCancelClicked(object? sender, EventArgs e) =>
        await DiscardEditingChangesAsync();

    private async void OnAttachDocumentClicked(object? sender, EventArgs e)
    {
        if (_item is null) return;
        try
        {
            var confirmed = await DisplayAlertAsync(
                "Enregistrer la pièce jointe",
                "Le document sera enregistré immédiatement. Il ne sera pas retiré si tu annules ensuite les modifications des champs du rendez-vous.",
                "Continuer",
                "Annuler");
            if (!confirmed) return;

            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Joindre un document au rendez-vous"
            });
            if (file is null) return;

            await using var stream = await file.OpenReadAsync();
            await _viewModel.AttachDocumentAsync(_item, stream, file.FileName, file.ContentType);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Pièce jointe impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenDocumentClicked(object? sender, EventArgs e)
    {
        if (_item is null || !_item.HasDocument) return;
        try
        {
            await Launcher.Default.OpenAsync(
                new OpenFileRequest("Ouvrir la pièce jointe", new ReadOnlyFile(_item.DocumentPath)));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenUrlClicked(object? sender, EventArgs e)
    {
        if (_item is null || !_item.HasUrl) return;
        try { await Launcher.Default.OpenAsync(_item.Url); }
        catch (Exception exception) { await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK"); }
    }
}
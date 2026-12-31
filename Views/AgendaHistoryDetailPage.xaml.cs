using Microsoft.Extensions.DependencyInjection;
using UltimateManager.ViewModels;
using System.ComponentModel;

namespace UltimateManager.Views;

public partial class AgendaHistoryDetailPage : ContentPage, IQueryAttributable
{
    private bool _isEditing = false;
    private bool _isSummaryUnlocked;

    public bool IsSummaryUnlocked
    {
        get => _isSummaryUnlocked;
        private set
        {
            if (_isSummaryUnlocked == value) return;
            _isSummaryUnlocked = value;
            OnPropertyChanged();
        }
    }
    private bool _isDirty;
    private string _statusText = string.Empty;
    private readonly RecordEditingSession _editingSession = new();
    private Dictionary<AgendaHistoryDisplayCell, string> _originalValues = [];
    private string _originalReport = string.Empty;
    private string _originalComments = string.Empty;
    private string _originalUrl = string.Empty;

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
    private void CaptureOriginalValues()
    {
        if (_item is null)
            return;

        var cells = _item.Blocks.SelectMany(block => block.Fields)
            .Concat(_item.DisplayCells)
            .Distinct()
            .ToList();

        foreach (var cell in cells)
        {
            cell.PropertyChanged -= OnAppointmentCellPropertyChanged;
            cell.PropertyChanged += OnAppointmentCellPropertyChanged;
        }

        _originalValues = cells.ToDictionary(cell => cell, cell => cell.Value ?? string.Empty);
        _originalReport = _item.Report ?? string.Empty;
        _originalComments = _item.Comments ?? string.Empty;
        _originalUrl = _item.Url ?? string.Empty;

        _item.PropertyChanged -= OnAppointmentPropertyChanged;
        _item.PropertyChanged += OnAppointmentPropertyChanged;
        var sessionValues = cells.Where(cell => cell.FieldDefinitionId != Guid.Empty)
            .GroupBy(cell => cell.FieldDefinitionId)
            .Select(group => new KeyValuePair<Guid, string>(group.Key, group.First().Value));
        _editingSession.Begin(sessionValues);
        IsDirty = false;
    }

    private void OnAppointmentCellPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AgendaHistoryDisplayCell.Value))
            RefreshDirtyState();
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

        var cellsChanged = _originalValues.Any(pair =>
            !string.Equals(pair.Key.Value ?? string.Empty, pair.Value, StringComparison.Ordinal));
        var sessionValues = _item.Blocks.SelectMany(block => block.Fields)
            .Concat(_item.DisplayCells)
            .Where(cell => cell.FieldDefinitionId != Guid.Empty)
            .GroupBy(cell => cell.FieldDefinitionId)
            .Select(group => new KeyValuePair<Guid, string>(group.Key, group.First().Value));
        var sessionDirty = _editingSession.RefreshDirty(sessionValues);
        IsDirty = sessionDirty || cellsChanged
            || !string.Equals(_item.Report ?? string.Empty, _originalReport, StringComparison.Ordinal)
            || !string.Equals(_item.Comments ?? string.Empty, _originalComments, StringComparison.Ordinal)
            || !string.Equals(_item.Url ?? string.Empty, _originalUrl, StringComparison.Ordinal);

        if (IsDirty && IsEditing && string.IsNullOrWhiteSpace(StatusText))
            StatusText = "Modifications en attente";
    }

    private void OnEditModeClicked(object? sender, EventArgs e)
    {
        CaptureOriginalValues();
        IsEditing = true;
        IsSummaryUnlocked = false;
        StatusText = "Modifications en cours…";
    }

    private void OnToggleSummaryLockClicked(object? sender, EventArgs e)
    {
        if (!IsSummaryUnlocked && !IsEditing)
        {
            CaptureOriginalValues();
            IsEditing = true;
            StatusText = "Modifications en cours…";
        }

        IsSummaryUnlocked = !IsSummaryUnlocked;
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
        if (block.Fields.Count > 0 && block.Fields[0].FieldDefinitionId != Guid.Empty)
            _editingSession.SetUnlocked(block.Fields[0].FieldDefinitionId, block.IsUnlocked);
        foreach (var field in block.Fields)
            field.IsUnlocked = block.IsUnlocked;

        // Summary has an independent lock and is never changed by block locks.

        // Closing the last lock without changing data must return to read-only
        // immediately; a real pending edit keeps the save/cancel bar available.
        if (!block.IsUnlocked && !_item!.Blocks.Any(item => item.IsUnlocked))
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
    private readonly IServiceProvider _services;

    public AgendaHistoryDetailPage(AgendaHistoryViewModel viewModel, IServiceProvider services)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    public AgendaHistoryDetailPage(AgendaHistoryViewModel viewModel, AgendaHistoryRecordItem item,
        IServiceProvider services) : this(viewModel, services)
    {
        _item = item ?? throw new ArgumentNullException(nameof(item));
        BindingContext = item;
        _isLoaded = true;
        CaptureOriginalValues();
    }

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
        try
        {
            // Reuse the exact ClientEditPage interaction surface: same floating add,
            // action bar, page tabs, drag coordinator, locks, undo/redo and save pipeline.
            editorPage = _services.GetRequiredService<ClientEditPage>();
            editorPage.PrepareExternalRecordLoad();
            await Navigation.PushAsync(editorPage);
            editorWasPushed = true;

            // Resolve data only after the editor is visible.
            var context = await _viewModel.GetRecordEditorContextAsync(_item.RecordId);
            await editorPage.LoadExternalRecordAsync(context.Record, context.Template, context.RequiredBlockId);
        }
        catch (Exception exception)
        {
            if (editorWasPushed)
                await Navigation.PopAsync();
            await DisplayAlertAsync("Modification de la structure impossible", exception.Message, "OK");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        try
        {
            if (_item is null) return;
            await _viewModel.SaveDetailsAsync(_item);
            CaptureOriginalValues();
            _editingSession.Complete();
            StatusText = "Modification sauvegardée";
            IsEditing = false;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("..");

    private void OnCancelClicked(object? sender, EventArgs e)
    {
        if (_item is not null)
        {
            foreach (var pair in _originalValues)
                pair.Key.Value = pair.Value;
            _item.Report = _originalReport;
            _item.Comments = _originalComments;
            _item.Url = _originalUrl;
            IsSummaryUnlocked = false;
            foreach (var block in _item.Blocks)
            {
                block.IsUnlocked = false;
                foreach (var field in block.Fields)
                    field.IsUnlocked = false;
            }
        }

        IsEditing = false;
        IsSummaryUnlocked = false;
        _editingSession.Complete();
        IsDirty = false;
        StatusText = string.Empty;
    }

    private async void OnAttachDocumentClicked(object? sender, EventArgs e)
    {
        if (_item is null) return;
        try
        {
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
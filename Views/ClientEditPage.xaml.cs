using System.Diagnostics;
using Microsoft.Maui.Graphics;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class ClientEditPage : ContentPage, IQueryAttributable
{
    private readonly ClientEditViewModel _viewModel;
    private readonly ILogger<ClientEditPage> _logger;
    private object? _lastLoggedDragOverTarget;
    private readonly StructureEditorEngine _dragCoordinator = new();
    private int _dropHandlerDepth;
    private readonly UltimateManager.Services.IClientService _clientService;
    private readonly UltimateManager.Services.IAutomaticBackupService _automaticBackupService;
    private readonly MeetingEditorPageFactory _meetingEditorPageFactory;
    private readonly TemplateClientSelectionPageFactory _selectionPageFactory;
    private bool _hasClientQuery;
    private bool _isPageActive;
    private bool _isOpeningLocationPicker;
    private DynamicRecordBlockItem? _insertTargetBlock;
    private View? _activeDropTarget;
    private Border? _activePageDropTarget;
    private ScrollView? _dragAutoScrollView;
    private double _dragAutoScrollDeltaX;
    private double _dragAutoScrollDeltaY;
    private bool _dragAutoScrollScheduled;
    private bool _dragAutoScrollTickInFlight;
        private bool _activeDropInsertAfter;
    private Border? _activeTailDropZone;
    private Grid? _activeInsertionZone;
    private Grid? _inactiveInsertionZone;
    private DynamicRecordBlockItem? _draggedSourceBlock;
    private DynamicRecordFieldItem? _draggedSourceField;
    private DynamicRecordBlockItem? _draggedFieldScopeBlock;
    private bool _isReorderDragActive;
    private bool _isBlockDragActive;
    private bool _isFieldDragActive;
    private Guid _draggedFieldParentBlockId;
    private ClipboardBlockSnapshot? _clipboardBlock;
    private ClipboardFieldSnapshot? _clipboardField;
    private bool _isCopyModeActive;

    public bool IsCopyModeActive
    {
        get => _isCopyModeActive;
        private set
        {
            if (_isCopyModeActive == value) return;
            _isCopyModeActive = value;
            SetCopyInsertionTargets(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(IsPageEndDropZoneVisible));
        }
    }

    public bool IsPageEndDropZoneVisible => IsBlockDragActive || IsCopyModeActive;

    private sealed record ClipboardFieldSnapshot(string Label, FieldType Type, string OptionsJson, string ValueJson);
    private sealed record ClipboardBlockSnapshot(string Name, IReadOnlyList<ClipboardFieldSnapshot> Fields);

    public bool IsReorderDragActive
    {
        get => _isReorderDragActive;
        private set
        {
            if (_isReorderDragActive == value)
                return;

            _isReorderDragActive = value;
            OnPropertyChanged();
        }
    }

    public bool IsBlockDragActive
    {
        get => _isBlockDragActive;
        private set { if (_isBlockDragActive == value) return; _isBlockDragActive = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsPageEndDropZoneVisible)); }
    }

    public bool IsFieldDragActive
    {
        get => _isFieldDragActive;
        private set { if (_isFieldDragActive == value) return; _isFieldDragActive = value; OnPropertyChanged(); }
    }

    private void LogDrag(string stage, object? sender = null, string? detail = null)
    {
        var context = GetDropTargetBindingContext(sender);
        var contextDescription = context switch
        {
            DynamicRecordBlockItem block =>
                $"Block:{block.BlockDefinitionId};Standalone:{block.IsStandaloneGroup};Fields:{block.Fields.Count}",
            DynamicRecordFieldItem field =>
                $"Field:{field.Id};Block:{field.Definition.BlockDefinitionId};Type:{field.FieldType};Label:{field.Label}",
            _ => context?.GetType().Name ?? "none"
        };

        _logger.LogInformation(
            "DragDrop {Stage}; Sender={Sender}; Context={Context}; Kind={Kind}; SourceId={SourceId}; ParentBlockId={ParentBlockId}; StructureEditing={StructureEditing}; Detail={Detail}",
            stage,
            sender?.GetType().Name ?? "none",
            contextDescription,
            _dragCoordinator.Kind,
            _dragCoordinator.SourceId,
            _dragCoordinator.ParentBlockId,
            _viewModel.IsStructureEditing,
            detail ?? string.Empty);
    }

    private void LogDragException(string stage, Exception exception, object? sender = null)
    {
        var context = GetDropTargetBindingContext(sender);
        _logger.LogError(
            exception,
            "DragDrop CRASH/ERROR at {Stage}; Sender={Sender}; ContextType={ContextType}; Kind={Kind}; SourceId={SourceId}; ParentBlockId={ParentBlockId}",
            stage,
            sender?.GetType().Name ?? "none",
            context?.GetType().Name ?? "none",
            _dragCoordinator.Kind,
            _dragCoordinator.SourceId,
            _dragCoordinator.ParentBlockId);
    }

    private void LogDragOverTarget(string stage, object? sender)
    {
        var context = GetDropTargetBindingContext(sender);
        if (ReferenceEquals(context, _lastLoggedDragOverTarget))
            return;

        _lastLoggedDragOverTarget = context;
        LogDrag(stage, sender, "Target changed");
    }

    private async void OnBlockFieldsEndDrop(object? sender, DropEventArgs e)
    {
        BeginDropHandler();
        e.Handled = true;
        try
        {
            LogDrag("BlockTail.Drop.Enter", sender);
            ResetDropTargetVisual();
            ResetInsertionZoneVisual();
            ResetTailDropZoneVisual();
            var dragText = await GetDragTextSafelyAsync(e);
            LogDrag("BlockTail.Drop.Payload", sender, dragText);
            if (!_viewModel.IsStructureEditing)
            {
                LogDrag("BlockTail.Drop.Rejected", sender, "Structure editing disabled");
                EndReorderDrag();
                return;
            }

            if (GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem targetBlock ||
                targetBlock.IsStandaloneGroup || !targetBlock.IsFieldEndDropTarget)
            {
                EndReorderDrag();
                return;
            }

            try
            {
                if (TryGetPaletteItem(e, dragText, out var paletteKind, out var paletteType, out _) && paletteKind == "field")
                {
                    e.Handled = true;
                    await _viewModel.AddFieldAsync(targetBlock, paletteType, string.Empty);

                    return;
                }

                if (!TryGetGuid(e, dragText, "client-field-id", out var sourceId) ||
                    !TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockId) ||
                    !_dragCoordinator.IsFieldDrag ||
                    sourceId != _dragCoordinator.SourceId ||
                    sourceBlockId != _dragCoordinator.ParentBlockId)
                    return;

                e.Handled = true;

                var source = _viewModel.EditableDynamicBlocks
                    .SelectMany(block => block.Fields)
                    .FirstOrDefault(field => field.Id == sourceId);
                var sourceBlock = source is null ? null : _viewModel.FindBlock(source);
                if (source is null || sourceBlock is null || sourceBlock.IsStandaloneGroup)
                    return;

                if (sourceBlock.BlockDefinitionId != sourceBlockId)
                    return;

                // Intra-block fields can only be reordered inside their original block.
                if (sourceBlock.BlockDefinitionId != targetBlock.BlockDefinitionId ||
                    targetBlock.BlockDefinitionId != _draggedFieldParentBlockId)
                    return;

                // A drag to the block tail is persisted as one atomic reorder.
                await _viewModel.MoveFieldToIndexAsync(
                    targetBlock, source, targetBlock.Fields.Count - 1);
            }
            catch (Exception exception)
            {
                LogDragException("BlockTail.Drop", exception, sender);
                await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
            }
            finally
            {
                LogDrag("BlockTail.Drop.Finally", sender);
                EndReorderDrag();
            }
                }
        finally
        {
            CompleteDropHandler();
        }
    }

    private async void OnPageEndDrop(object? sender, DropEventArgs e)
    {
        BeginDropHandler();
        e.Handled = true;
        try
        {
            LogDrag("PageTail.Drop.Enter", sender);
            ResetDropTargetVisual();
            ResetTailDropZoneVisual();
            var dragText = await GetDragTextSafelyAsync(e);
            LogDrag("PageTail.Drop.Payload", sender, dragText);
            if (!_viewModel.IsStructureEditing)
            {
                LogDrag("PageTail.Drop.Rejected", sender, "Structure editing disabled");
                EndReorderDrag();
                return;
            }

            try
            {
                if (TryGetListKey(e, dragText, out var sourceListKey))
                {
                    if (!_dragCoordinator.IsListDrag ||
                        !string.Equals(sourceListKey, _dragCoordinator.SourceKey, StringComparison.OrdinalIgnoreCase))
                        return;

                    e.Handled = true;
                    await _viewModel.MovePageItemToEndAsync(
                        "List", Guid.Empty, objectKey: sourceListKey);
                    return;
                }

                if (TryGetGuid(e, dragText, "client-block-id", out var sourceBlockId))
                {
                    if (!_dragCoordinator.IsBlockDrag || sourceBlockId != _dragCoordinator.SourceId)
                        return;

                    e.Handled = true;
                    await _viewModel.MovePageItemToEndAsync("Block", sourceBlockId);
                    return;
                }

                if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                    TryGetGuid(e, dragText, "client-field-block-id", out var sourceParentBlockId) &&
                    sourceParentBlockId == Guid.Empty)
                {
                    if (!_dragCoordinator.IsBlockDrag || sourceFieldId != _dragCoordinator.SourceId)
                        return;

                    e.Handled = true;
                    await _viewModel.MovePageItemToEndAsync("Field", sourceFieldId);
                }
            }
            catch (Exception exception)
            {
                LogDragException("PageTail.Drop", exception, sender);
                await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
            }
            finally
            {
                LogDrag("PageTail.Drop.Finally", sender);
                EndReorderDrag();
            }
                }
        finally
        {
            CompleteDropHandler();
        }
    }

    public ClientEditPage(
        ClientEditViewModel viewModel,
        UltimateManager.Services.IClientService clientService,
        UltimateManager.Services.IAutomaticBackupService automaticBackupService,
        MeetingEditorPageFactory meetingEditorPageFactory,
        TemplateClientSelectionPageFactory selectionPageFactory,
        ILogger<ClientEditPage> logger)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _viewModel.DiagnosticSink = message => _logger.LogInformation("{LoadDiagnostic}", message);
        _clientService = clientService ?? throw new ArgumentNullException(nameof(clientService));
        _automaticBackupService = automaticBackupService ?? throw new ArgumentNullException(nameof(automaticBackupService));
        _meetingEditorPageFactory = meetingEditorPageFactory ?? throw new ArgumentNullException(nameof(meetingEditorPageFactory));
        _selectionPageFactory = selectionPageFactory ?? throw new ArgumentNullException(nameof(selectionPageFactory));
        BindingContext = _viewModel;
        _viewModel.Load(null);
    }

    /// <summary>
    /// Opens an existing dynamic record in the same editor surface and interaction
    /// pipeline used by contact sheets (drag/drop, insertion zones, locks and history).
    /// </summary>
    public void PrepareExternalRecordLoad()
    {
        _hasClientQuery = true;
        _viewModel.IsBusy = true;
    }

    public async Task LoadExternalRecordAsync(EntityRecordModel record, TemplateDefinition template, Guid requiredBlockId)
    {
        _hasClientQuery = true;
        try
        {
            await _viewModel.LoadExternalRecordAsync(record, template, requiredBlockId);
            Title = _viewModel.IsExternalRecord
                ? "Structure de la fiche rendez-vous"
                : template.Template.Name;
        }
        finally
        {
            _viewModel.IsBusy = false;
        }
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        _isPageActive = true;
        try
        {
            if (!_hasClientQuery && !_viewModel.IsTemplateSelectionLoaded)
            {
                var loadTimer = Stopwatch.StartNew();
                await _viewModel.LoadTemplateSelectionAsync(Guid.Empty);
                _logger.LogInformation(
                    "ClientEditPage.Load.NewContactCompleted; TotalElapsedMs={ElapsedMs}",
                    loadTimer.ElapsedMilliseconds);
            }
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "ClientEditPage.Appearing.LoadFailed");
            try { await DisplayAlertAsync("Chargement impossible", exception.Message, "OK"); }
            catch (Exception alertException)
            {
                _logger.LogError(alertException, "ClientEditPage.Appearing.AlertFailed");
            }
        }
    }

    public async void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        var navigationTimer = Stopwatch.StartNew();
        try
        {
            _hasClientQuery = false;
            if (!query.TryGetValue("id", out var value) || !Guid.TryParse(value?.ToString(), out var id))
            {
                _viewModel.Load(null);
                return;
            }

            _hasClientQuery = true;
            var modeValue = query.TryGetValue("mode", out var mode) ? mode?.ToString() : "content";
            var structureEditing = string.Equals(modeValue, "structure", StringComparison.OrdinalIgnoreCase);
            if (!structureEditing && !string.Equals(modeValue, "content", StringComparison.OrdinalIgnoreCase))
            {
                await Shell.Current.GoToAsync("..");
                return;
            }

            var clientTimer = Stopwatch.StartNew();
            var client = await _clientService.GetByIdAsync(id);
            _logger.LogInformation(
                "ClientEditPage.Load.ClientLookupCompleted; ElapsedMs={ElapsedMs}; ClientFound={ClientFound}",
                clientTimer.ElapsedMilliseconds, client is not null);
            _viewModel.Load(client, structureEditing);
            _logger.LogInformation(
                "ClientEditPage.Load.CoreViewModelCompleted; ElapsedMs={ElapsedMs}",
                clientTimer.ElapsedMilliseconds);
            await _viewModel.LoadTemplateSelectionAsync(id);
            _logger.LogInformation(
                "ClientEditPage.Load.NavigationCompleted; TotalElapsedMs={ElapsedMs}",
                navigationTimer.ElapsedMilliseconds);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception,
                "ClientEditPage.Load.Failed; ElapsedMs={ElapsedMs}",
                navigationTimer.ElapsedMilliseconds);
            await DisplayAlertAsync("Chargement impossible", exception.Message, "OK");
        }
    }

    protected override async void OnDisappearing()
    {
        _isPageActive = false;
        try
        {
            // Opening an in-app modal (Google Maps location picker, agenda editor,
            // document picker, etc.) temporarily hides this page; it is not leaving
            // the contact editor. Keep the current autosave session alive and avoid
            // presenting a false "unsaved changes" warning.
            if (!_isOpeningLocationPicker && Navigation.ModalStack.Count == 0)
                await _viewModel.FlushAutoSaveAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modifications non sauvegardées", exception.Message, "OK");
        }
        finally
        {
            try
            {
                if (_dragCoordinator.IsActive || IsReorderDragActive)
                    EndReorderDrag();
            }
            catch (Exception exception)
            {
                LogDragException("Page.Disappearing.Cleanup", exception);
            }

            base.OnDisappearing();
        }
    }

    private async void OnTemplateChanged(object? sender, EventArgs e)
    {
        if (sender is Picker { SelectedItem: EntityTemplate template })
        {
            await _viewModel.SelectTemplateAsync(template);
        }
    }

    private async void OnPageSwiped(object? sender, SwipedEventArgs e)
    {
        var pages = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var index = pages.FindIndex(page => page.Id == _viewModel.SelectedPageId);
        var target = index + (e.Direction == SwipeDirection.Left ? 1 : -1);
        if (index >= 0 && target >= 0 && target < pages.Count)
        {
            await _viewModel.FlushAutoSaveAsync();
            _viewModel.SelectPage(pages[target].Id);
        }
    }

    private async void OnPageSelected(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not DynamicFormTemplatePage page)
            return;

        // A structure draft is in-memory only. Flushing field autosave here can
        // contend with the record load and make page navigation appear frozen.
        if (!_viewModel.IsStructureEditing)
            await _viewModel.FlushAutoSaveAsync();

        _viewModel.SelectPage(page.Id);
    }

    private void OnFloatingAddClicked(object? sender, EventArgs e)
    {
        if (!_viewModel.IsStructureEditing)
            return;
        ShowAddElementSheet(null);
    }

    private async void OnBlockLockClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsStructureEditing || sender is not Button { BindingContext: DynamicRecordBlockItem block }) return;
        try
        {
            await _viewModel.ToggleBlockLockAsync(block);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnAddPageClicked(object? sender, EventArgs e) => await AddPageAsync();


    private void SetCopyInsertionTargets(bool active)
    {
        foreach (var block in _viewModel.EditableDynamicBlocks)
        {
            block.IsReorderTarget = active && _clipboardBlock is not null && !block.IsStandaloneGroup;
            block.IsDropTargetEnabled = block.IsReorderTarget;
            block.IsFieldEndDropTarget = false;
            foreach (var field in block.Fields)
            {
                field.IsReorderTarget = active && _clipboardField is not null;
                field.IsDropTargetEnabled = field.IsReorderTarget;
            }
        }
    }

    private static ClipboardFieldSnapshot CaptureField(DynamicRecordFieldItem field) =>
        new(field.Label, field.FieldType, field.Definition.OptionsJson, field.SerializeValue());

    private void ActivateFieldClipboard(DynamicRecordFieldItem field)
    {
        _clipboardField = CaptureField(field);
        _clipboardBlock = null;
        IsCopyModeActive = true;
    }

    private async Task PasteClipboardAsync()
    {
        if (_clipboardBlock is null && _clipboardField is null) return;
        using var structureChange = _viewModel.BeginStructureChange();
        try
        {
            if (_clipboardBlock is { } blockSnapshot)
            {
                var pastedBlock = await _viewModel.AddBlockAsync($"{blockSnapshot.Name} (copie)");
                foreach (var fieldSnapshot in blockSnapshot.Fields)
                {
                    await _viewModel.AddFieldAsync(pastedBlock, fieldSnapshot.Type, fieldSnapshot.Label);
                    var pastedField = pastedBlock.Fields.LastOrDefault();
                    if (pastedField is not null)
                        await RestoreClipboardFieldAsync(pastedField, fieldSnapshot);
                }
            }
            else if (_clipboardField is { } fieldSnapshot)
            {
                var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
                var pageBlockIds = page?.Items.Where(item => string.Equals(item.Type, "Block", StringComparison.OrdinalIgnoreCase))
                    .Select(item => item.BlockId).ToHashSet() ?? [];
                var targets = _viewModel.EditableDynamicBlocks
                    .Where(item => !item.IsStandaloneGroup && pageBlockIds.Contains(item.BlockDefinitionId)).ToList();
                var targetChoices = targets.Select((item, index) => new
                {
                    Item = item,
                    Option = $"{item.Name} ({index + 1})"
                }).ToList();
                var choices = new[] { "Champ indépendant" }.Concat(targetChoices.Select(item => item.Option)).ToArray();
                var destination = await DisplayActionSheetAsync("Coller le champ dans…", "Annuler", null, choices);
                if (destination is null || destination == "Annuler") return;
                if (destination == "Champ indépendant")
                {
                    var existingIds = _viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).Select(item => item.Id).ToHashSet();
                    await _viewModel.AddStandaloneFieldAsync(fieldSnapshot.Type, fieldSnapshot.Label);
                    var pasted = _viewModel.EditableDynamicBlocks.SelectMany(item => item.Fields).FirstOrDefault(item => !existingIds.Contains(item.Id));
                    if (pasted is not null) await RestoreClipboardFieldAsync(pasted, fieldSnapshot);
                }
                else
                {
                    var targetOptionIndex = Array.FindIndex(targetChoices.ToArray(), item => item.Option == destination);
                    if (targetOptionIndex < 0) return;
                    var target = targetChoices[targetOptionIndex].Item;
                    await _viewModel.AddFieldAsync(target, fieldSnapshot.Type, fieldSnapshot.Label);
                    var pasted = target.Fields.LastOrDefault();
                    if (pasted is not null) await RestoreClipboardFieldAsync(pasted, fieldSnapshot);
                }
            }

            await _viewModel.SaveDynamicAsync();
            _clipboardBlock = null;
            _clipboardField = null;
            IsCopyModeActive = false;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Collage impossible", exception.Message, "OK");
        }
    }

    private async Task RestoreClipboardFieldAsync(DynamicRecordFieldItem target, ClipboardFieldSnapshot snapshot)
    {
        if (target.IsDropdown && !string.IsNullOrWhiteSpace(snapshot.OptionsJson))
        {
            try
            {
                var options = JsonSerializer.Deserialize<List<string>>(snapshot.OptionsJson) ?? [];
                if (options.Count >= 2)
                    await _viewModel.UpdateFieldOptionsAsync(target, string.Join("; ", options));
            }
            catch (JsonException) { }
        }
        if (!string.IsNullOrWhiteSpace(snapshot.ValueJson))
            target.RestoreSerializedValue(snapshot.ValueJson);
    }


    private async void OnPasteBeforeInsertionClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button) return;
        using var structureChange = _viewModel.BeginStructureChange();
        try
        {
            if (_clipboardBlock is { } blockSnapshot &&
                button.BindingContext is DynamicRecordBlockItem targetBlock &&
                !targetBlock.IsStandaloneGroup)
            {
                var pastedBlock = await _viewModel.AddBlockAsync($"{blockSnapshot.Name} (copie)");
                foreach (var snapshot in blockSnapshot.Fields)
                {
                    await _viewModel.AddFieldAsync(pastedBlock, snapshot.Type, snapshot.Label);
                    if (pastedBlock.Fields.LastOrDefault() is { } field)
                        await RestoreClipboardFieldAsync(field, snapshot);
                }
                await _viewModel.MovePageItemOnSelectedPageAsync(
                    "Block", pastedBlock.BlockDefinitionId, "Block", targetBlock.BlockDefinitionId);
            }
            else if (_clipboardField is { } fieldSnapshot &&
                     button.BindingContext is DynamicRecordFieldItem targetField)
            {
                var fieldTargetBlock = _viewModel.FindBlock(targetField);
                if (fieldTargetBlock is null) return;

                if (fieldTargetBlock.IsStandaloneGroup)
                {
                    var existingIds = fieldTargetBlock.Fields.Select(item => item.Id).ToHashSet();
                    await _viewModel.AddStandaloneFieldAsync(fieldSnapshot.Type, fieldSnapshot.Label);
                    var pasted = fieldTargetBlock.Fields.LastOrDefault(item => !existingIds.Contains(item.Id));
                    if (pasted is not null)
                    {
                        await _viewModel.MovePageItemOnSelectedPageAsync(
                            "Field", pasted.Id, "Field", targetField.Id);
                        await RestoreClipboardFieldAsync(pasted, fieldSnapshot);
                    }
                }
                else
                {
                    await _viewModel.AddFieldAsync(fieldTargetBlock, fieldSnapshot.Type, fieldSnapshot.Label);
                    var pasted = fieldTargetBlock.Fields.LastOrDefault();
                    if (pasted is not null)
                    {
                        var targetIndex = fieldTargetBlock.Fields.IndexOf(targetField);
                        var pastedIndex = fieldTargetBlock.Fields.IndexOf(pasted);
                        if (targetIndex >= 0 && pastedIndex >= 0 && targetIndex != pastedIndex)
                            await _viewModel.MoveFieldAsync(fieldTargetBlock, pasted, targetIndex - pastedIndex);
                        await RestoreClipboardFieldAsync(pasted, fieldSnapshot);
                    }
                }
            }
            else return;

            await _viewModel.SaveDynamicAsync();
            _clipboardBlock = null;
            _clipboardField = null;
            IsCopyModeActive = false;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Collage impossible", exception.Message, "OK");
        }
    }

    private async void OnPasteAtPageEndClicked(object? sender, EventArgs e) => await PasteClipboardAsync();

    private async void OnPageOptionsClicked(object? sender, EventArgs e)
    {
        var actions = new List<string> { "Copier la page", "Renommer", "Déplacer", "Supprimer", "Enregistrer la fiche comme modèle" };
        if (_clipboardBlock is not null || _clipboardField is not null)
        {
            actions.Insert(0, "Coller ici");
            actions.Insert(1, "Annuler la copie");
        }
        var selected = await DisplayActionSheetAsync("Options de la page", "Annuler", null, actions.ToArray());

        switch (selected)
        {
            case "Coller ici": await PasteClipboardAsync(); break;
            case "Annuler la copie": _clipboardBlock = null; _clipboardField = null; IsCopyModeActive = false; break;
            case "Copier la page":
                try { await _viewModel.CopySelectedPageAsync(); }
                catch (Exception exception) { await DisplayAlertAsync("Copie impossible", exception.Message, "OK"); }
                break;
            case "Renommer": OnRenamePageClicked(sender, e); break;
            case "Déplacer": OnMovePageClicked(sender, e); break;
            case "Supprimer": OnDeletePageClicked(sender, e); break;
            case "Enregistrer la fiche comme modèle": OnSaveStructureAsTemplateClicked(sender, e); break;
        }
    }

    private async void OnBlockLockIconClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsStructureEditing ||
            GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem block ||
            block.IsSystemRequired)
            return;

        try
        {
            await _viewModel.ToggleBlockLockAsync(block);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modification impossible", exception.Message, "OK");
        }
    }

    private async void OnListObjectOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem { IsListObject: true } item } ||
            !_viewModel.IsStructureEditing || string.IsNullOrWhiteSpace(item.ListKey))
            return;

        var actions = new[] { "Déplacer vers une autre page…", "Retirer de cette page" };
        var selected = await DisplayActionSheetAsync(
            $"Options — {item.Name}",
            "Annuler",
            null,
            actions);

        if (selected == "Retirer de cette page")
        {
            var confirmed = await DisplayAlertAsync(
                "Retirer l’objet",
                $"Retirer « {item.Name} » de cette page ? Les rendez-vous et leurs données ne seront pas supprimés.",
                "Retirer",
                "Annuler");
            if (confirmed)
                await _viewModel.RemoveListObjectFromPageAsync(item.ListKey);
            return;
        }

        if (selected != "Déplacer vers une autre page…")
            return;

        var sourcePage = _viewModel.Pages.FirstOrDefault(page => page.Items.Any(entry =>
            string.Equals(entry.Type, "List", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(entry.ObjectKey, item.ListKey, StringComparison.OrdinalIgnoreCase)));
        if (sourcePage is null)
            return;

        var targets = _viewModel.Pages
            .Where(page => page.Id != sourcePage.Id)
            .OrderBy(page => page.DisplayOrder)
            .ToList();
        if (targets.Count == 0)
        {
            await DisplayAlertAsync("Déplacement impossible", "Ajoutez une autre page avant de déplacer cet objet.", "OK");
            return;
        }

        var choices = targets.Select((page, index) => $"{index + 1}. {page.Title}").ToArray();
        var choice = await DisplayActionSheetAsync("Déplacer vers quelle page ?", "Annuler", null, choices);
        var targetIndex = Array.IndexOf(choices, choice);
        if (targetIndex < 0)
            return;

        await _viewModel.MovePageItemToPageAsync(
            "List", Guid.Empty, targets[targetIndex].Id, objectKey: item.ListKey);
    }

    private async void OnBlockOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block } ||
            block.IsStandaloneGroup || !_viewModel.IsStructureEditing)
            return;
        // The required agenda section is movable/copyable, but cannot be deleted:
        // it anchors every appointment record and its custom detail fields.
        var actions = block.IsSystemRequired
            ? new[] { "Déplacer vers…", "Copier", "Enregistrer comme modèle" }
            : new[] { "Déplacer vers…", "Copier", "Enregistrer comme modèle", "Supprimer le bloc" };
        var selected = await DisplayActionSheetAsync(
            block.IsStandaloneGroup ? "Champ autonome" : $"Bloc « {block.Name} »",
            "Annuler",
            null,
            actions);

        if (selected == "Copier")
        {
            _clipboardBlock = new ClipboardBlockSnapshot(block.Name, block.Fields.Select(CaptureField).ToList());
            _clipboardField = null;
            IsCopyModeActive = true;
        }
        else if (selected == "Déplacer vers…")
        {
            var orderedBlocks = _viewModel.EditableDynamicBlocks
                .Where(item => !item.IsStandaloneGroup)
                .ToList();
            var sourceIndex = orderedBlocks.FindIndex(item => item.BlockDefinitionId == block.BlockDefinitionId);
            var others = orderedBlocks
                .Where((item, index) => index != sourceIndex &&
                    (sourceIndex < 0 || index != sourceIndex + 1))
                .ToList();
            if (others.Count == 0) return;
            // Numbered choices distinguish duplicate or empty labels. The actual
            // destination is resolved from the snapshot by its stable definition ID.
            var choices = others.Select((item, index) => $"{index + 1}. {item.Name}").ToArray();
            var selectedTarget = await DisplayActionSheetAsync(
                "Placer avant quel bloc ?",
                "Annuler",
                null,
                choices);
            var targetIndex = Array.IndexOf(choices, selectedTarget);
            if (targetIndex >= 0)
                await _viewModel.MoveBlockOnSelectedPageAsync(block.BlockDefinitionId, others[targetIndex].BlockDefinitionId);
        }
        else if (selected == "Enregistrer comme modèle")
            OnSaveBlockAsTemplateClicked(sender, e);
        else if (selected == "Supprimer le bloc")
            OnDeleteBlockClicked(sender, e);
    }

    private async void OnFieldOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field } ||
            !_viewModel.IsStructureEditing)
            return;

        var isProtectedAgendaField = _viewModel.IsExternalRecord && field.IsStructureProtected;
        var sourceBlock = _viewModel.FindBlock(field);
        if (sourceBlock is null || sourceBlock.IsStandaloneGroup)
        {
            var standaloneActions = isProtectedAgendaField
                ? new[] { "Copier" }
                : new[] { "Déplacer vers…", "Copier", "Supprimer le champ" };
            var standaloneChoice = await DisplayActionSheetAsync(
                $"Champ autonome « {field.Label} »",
                "Annuler",
                null,
                standaloneActions);
            if (standaloneChoice == "Copier")
                ActivateFieldClipboard(field);
            else if (standaloneChoice == "Déplacer vers…")
                await MovePageItemAsync("Field", field.Id, field.Label);
            else if (standaloneChoice == "Supprimer le champ")
                OnDeleteFieldClicked(sender, e);
            return;
        }

        var fieldActions = isProtectedAgendaField
            ? new[] { "Déplacer vers…", "Copier" }
            : new[] { "Déplacer vers…", "Copier", "Supprimer le champ" };
        var selected = await DisplayActionSheetAsync(
            $"Champ « {field.Label} »",
            "Annuler",
            null,
            fieldActions);

        if (selected == "Copier")
            ActivateFieldClipboard(field);
        else if (selected == "Déplacer vers…")
        {
            var currentIndex = sourceBlock.Fields.IndexOf(field);
            var validTargets = sourceBlock.Fields
                .Select((item, index) => (Item: item, Index: index))
                .Where(entry => entry.Item.Id != field.Id &&
                    (entry.Index != currentIndex + 1))
                .ToList();
            // Labels are presentation only and may be empty or duplicated. Numbered
            // options keep the user choice unambiguous; mutations still resolve to IDs.
            var choices = validTargets
                .Select((entry, index) => $"{index + 1}. Avant : {entry.Item.Label}")
                .ToList();
            var endIndex = sourceBlock.Fields.Count - 1;
            var hasEndOption = currentIndex != endIndex;
            if (hasEndOption)
                choices.Add($"{choices.Count + 1}. À la fin du bloc");
            if (choices.Count == 0) return;

            var position = await DisplayActionSheetAsync("Nouvelle position", "Annuler", null, choices.ToArray());
            if (string.IsNullOrWhiteSpace(position) || position == "Annuler") return;
            var choiceIndex = choices.IndexOf(position);
            if (choiceIndex < 0) return;
            int targetIndex;
            if (hasEndOption && choiceIndex == validTargets.Count)
                targetIndex = endIndex;
            else if (choiceIndex < validTargets.Count)
                targetIndex = validTargets[choiceIndex].Index;
            else
                return;

            var offset = targetIndex - currentIndex;
            if (offset != 0)
                await _viewModel.MoveFieldAsync(sourceBlock, field, offset);
        }
        else if (selected == "Supprimer le champ")
            OnDeleteFieldClicked(sender, e);
    }

    private async void OnMovePageClicked(object? sender, EventArgs e)
    {
        var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
        if (page is null) return;
        var ordered = _viewModel.Pages.OrderBy(item => item.DisplayOrder).ToList();
        var currentIndex = ordered.FindIndex(item => item.Id == page.Id);
        var otherPages = ordered.Where(item => item.Id != page.Id).ToList();
        var choices = otherPages.Select((item, index) => $"Avant : {item.Title} ({index + 1})").Append("À la fin").ToArray();
        var selected = await DisplayActionSheetAsync($"Déplacer « {page.Title} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(selected) || selected == "Annuler") return;
        var selectedIndex = Array.IndexOf(choices, selected);
        if (selectedIndex < 0) return;
        var targetIndex = selected == "À la fin"
            ? ordered.Count - 1
            : ordered.FindIndex(item => item.Id == otherPages[selectedIndex].Id);
        if (selected != "À la fin" && currentIndex < targetIndex) targetIndex--;
        if (targetIndex < 0 || targetIndex == currentIndex) return;
        await _viewModel.MovePageAsync(page.Id, targetIndex - currentIndex);
    }
    private async void OnRenamePageClicked(object? sender, EventArgs e)
    {
        var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
        if (page is null) return;
        var title = await DisplayPromptAsync("Renommer la page", "Nouveau titre", "Enregistrer", "Annuler", page.Title);
        if (title is null) return;
        try { await _viewModel.RenamePageAsync(page.Id, title); }
        catch (Exception exception) { await DisplayAlertAsync("Modification impossible", exception.Message, "OK"); }
    }

    private async void OnDeletePageClicked(object? sender, EventArgs e)
    {
        var page = _viewModel.Pages.FirstOrDefault(item => item.Id == _viewModel.SelectedPageId);
        if (page is null || !await DisplayAlertAsync("Supprimer la page", $"Supprimer « {page.Title} » ? Ses éléments seront déplacés sur une autre page.", "Supprimer", "Annuler"))
            return;
        try { await _viewModel.DeletePageAsync(page.Id); }
        catch (Exception exception) { await DisplayAlertAsync("Suppression impossible", exception.Message, "OK"); }
    }

    private async void OnAddStructureItemClicked(object? sender, EventArgs e)
    {
        var action = await DisplayActionSheetAsync(
            "Ajouter à la fiche",
            "Annuler",
            null,
            "Ajouter une page",
            "Ajouter un bloc",
            "Ajouter un champ indépendant",
            "Ajouter une liste");
        switch (action)
        {
            case "Ajouter une page": OnAddPageClicked(sender, e); break;
            case "Ajouter un bloc": OnAddBlockClicked(sender, e); break;
            case "Ajouter un champ indépendant": OnAddStandaloneFieldClicked(sender, e); break;
            case "Ajouter une liste": OnAddListFromSheetClicked(sender, e); break;
        }
    }

    private async Task OpenAgendaHistoryAsync()
    {
        if (!_viewModel.IsEditing || _viewModel.ClientId == Guid.Empty)
        {
            await DisplayAlertAsync(
                "Historique indisponible",
                "Enregistrez d’abord la fiche contact pour ouvrir son historique agenda.",
                "OK");
            return;
        }

        await Shell.Current.GoToAsync(
            $"{nameof(AgendaHistoryPage)}?contactId={_viewModel.ClientId}");
    }

    private void OnPaletteBlockDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("PaletteBlock.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing) { e.Cancel = true; LogDrag("PaletteBlock.Cancelled", sender, "Structure editing disabled"); return; }
            e.Data.Text = "UltimateManager|palette|block";
            e.Data.Properties["palette-item-kind"] = "block";
            LogDrag("PaletteBlock.Prepared", sender, e.Data.Text);
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("PaletteBlock.Start", exception, sender);
        }
    }

    private void OnPaletteFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("PaletteField.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing ||
                GetDropTargetBindingContext(sender) is not FieldPaletteItem item)
            {
                e.Cancel = true;
                LogDrag("PaletteField.Cancelled", sender, "Structure editing disabled or palette binding missing");
                return;
            }

            e.Data.Text = $"UltimateManager|palette|field|{item.Type}|{Uri.EscapeDataString(item.Label)}";
            e.Data.Properties["palette-item-kind"] = "field";
            e.Data.Properties["palette-field-type"] = item.Type.ToString();
            e.Data.Properties["palette-field-label"] = item.Label;
            LogDrag("PaletteField.Prepared", sender, $"Type={item.Type}; Label={item.Label}");
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("PaletteField.Start", exception, sender);
        }
    }

    private void OnPageDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("Page.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing || _dragCoordinator.IsActive ||
                GetDropTargetBindingContext(sender) is not DynamicFormTemplatePage page)
            {
                e.Cancel = true;
                LogDrag("Page.Cancelled", sender, "Structure editing disabled, drag already active, or page binding missing");
                return;
            }

            _dragCoordinator.Begin(StructureEditorEngine.DragKind.Page, page.Id);
            IsReorderDragActive = true;
            e.Data.Text = $"UltimateManager|page|{page.Id}";
            e.Data.Properties["client-page-id"] = page.Id.ToString();
            LogDrag("Page.Prepared", sender, e.Data.Text);
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("Page.Start", exception, sender);
            try { EndReorderDrag(); }
            catch (Exception cleanupException) { LogDragException("Page.Start.Cleanup", cleanupException, sender); }
        }
    }

    private void OnReorderSurfaceDragOver(object? sender, DragEventArgs e)
    {
        try
        {
            if (!_viewModel.IsStructureEditing || !_dragCoordinator.IsActive || _dragCoordinator.IsPageDrag)
            {
                StopDragAutoScroll(ClientEditScrollView);
                return;
            }

            var pageTabsPosition = e.GetPosition(PageTabsScrollView);
            if (pageTabsPosition is { } tabPoint &&
                tabPoint.X >= 0 && tabPoint.X <= PageTabsScrollView.Width &&
                tabPoint.Y >= 0 && tabPoint.Y <= PageTabsScrollView.Height)
            {
                StopDragAutoScroll(ClientEditScrollView);
                return;
            }

            UpdateDragAutoScroll(e, ClientEditScrollView, horizontal: false);
        }
        catch (Exception exception)
        {
            StopDragAutoScroll(ClientEditScrollView);
            LogDragException("AutoScroll.Surface", exception, sender);
        }
    }

    private void OnReorderSurfaceDragLeave(object? sender, DragEventArgs e) =>
        StopDragAutoScroll(ClientEditScrollView);

    private void OnPageTabsSurfaceDragOver(object? sender, DragEventArgs e)
    {
        if (!_viewModel.IsStructureEditing || !_dragCoordinator.IsActive || _dragCoordinator.IsFieldDrag)
        {
            StopDragAutoScroll(PageTabsScrollView);
            return;
        }

        UpdateDragAutoScroll(e, PageTabsScrollView, horizontal: true);
    }

    private void OnPageTabsSurfaceDragLeave(object? sender, DragEventArgs e) =>
        StopDragAutoScroll(PageTabsScrollView);

    private void UpdateDragAutoScroll(DragEventArgs e, ScrollView scrollView, bool horizontal)
    {
        if (!_dragCoordinator.IsActive || scrollView.Width <= 0 || scrollView.Height <= 0)
        {
            StopDragAutoScroll(scrollView);
            return;
        }

        try
        {
            var position = e.GetPosition(scrollView);
            if (position is null)
            {
                StopDragAutoScroll(scrollView);
                return;
            }

            _dragAutoScrollView = scrollView;
            _dragAutoScrollDeltaX = horizontal
                ? StructureEditorEngine.GetEdgeScrollDelta(position.Value.X, scrollView.Width)
                : 0;
            _dragAutoScrollDeltaY = horizontal
                ? 0
                : StructureEditorEngine.GetEdgeScrollDelta(position.Value.Y, scrollView.Height);

            if (Math.Abs(_dragAutoScrollDeltaX) < 0.1 &&
                Math.Abs(_dragAutoScrollDeltaY) < 0.1)
            {
                StopDragAutoScroll(scrollView);
                return;
            }

            ScheduleDragAutoScroll();
        }
        catch (Exception exception)
        {
            StopDragAutoScroll(scrollView);
            LogDragException("AutoScroll.Position", exception, scrollView);
        }
    }

    private void ScheduleDragAutoScroll()
    {
        if (_dragAutoScrollScheduled || _dragAutoScrollTickInFlight)
            return;

        _dragAutoScrollScheduled = true;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(32), () =>
        {
            _dragAutoScrollScheduled = false;
            _ = RunDragAutoScrollTickAsync();
        });
    }

    private async Task RunDragAutoScrollTickAsync()
    {
        var scrollView = _dragAutoScrollView;
        if (!_dragCoordinator.IsActive || scrollView is null ||
            (Math.Abs(_dragAutoScrollDeltaX) < 0.1 && Math.Abs(_dragAutoScrollDeltaY) < 0.1))
        {
            StopDragAutoScroll();
            return;
        }

        var currentX = scrollView.ScrollX;
        var currentY = scrollView.ScrollY;
        var maximumX = Math.Max(0, scrollView.ContentSize.Width - scrollView.Width);
        var maximumY = Math.Max(0, scrollView.ContentSize.Height - scrollView.Height);
        var targetX = Math.Clamp(currentX + _dragAutoScrollDeltaX, 0, maximumX);
        var targetY = Math.Clamp(currentY + _dragAutoScrollDeltaY, 0, maximumY);

        if (Math.Abs(targetX - currentX) < 0.1 && Math.Abs(targetY - currentY) < 0.1)
        {
            StopDragAutoScroll();
            return;
        }

        _dragAutoScrollTickInFlight = true;
        try
        {
            await scrollView.ScrollToAsync(targetX, targetY, animated: false);
        }
        catch (Exception exception)
        {
            StopDragAutoScroll();
            LogDragException("AutoScroll.Tick", exception, scrollView);
        }
        finally
        {
            _dragAutoScrollTickInFlight = false;
            if (_dragCoordinator.IsActive && _dragAutoScrollView is not null &&
                (Math.Abs(_dragAutoScrollDeltaX) >= 0.1 || Math.Abs(_dragAutoScrollDeltaY) >= 0.1))
                ScheduleDragAutoScroll();
        }
    }

    private void StopDragAutoScroll(ScrollView? expectedView = null)
    {
        if (expectedView is not null && !ReferenceEquals(_dragAutoScrollView, expectedView))
            return;

        _dragAutoScrollView = null;
        _dragAutoScrollDeltaX = 0;
        _dragAutoScrollDeltaY = 0;
    }

    private void OnPageTabDragOver(object? sender, DragEventArgs e)
    {
        if (!_dragCoordinator.IsFieldDrag)
            UpdateDragAutoScroll(e, PageTabsScrollView, horizontal: true);
        try
        {
            if (!_viewModel.IsStructureEditing ||
                GetDropTargetBindingContext(sender) is not DynamicFormTemplatePage targetPage)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                ResetPageDropTargetVisual();
                return;
            }

            var isPaletteBlock =
                e.Data.Properties.TryGetValue("palette-item-kind", out var paletteKind) &&
                string.Equals(paletteKind?.ToString(), "block", StringComparison.Ordinal);
            var canMovePage = _dragCoordinator.CanTargetPage(targetPage.Id);
            var sourceIsBlock = _draggedSourceBlock is { IsStandaloneGroup: false, IsListObject: false } sourceBlock &&
                                sourceBlock.BlockDefinitionId == _dragCoordinator.SourceId;
            var sourceIsStandaloneField = _draggedSourceBlock is { IsStandaloneGroup: true } &&
                                          _draggedSourceField?.Id == _dragCoordinator.SourceId &&
                                          _draggedFieldParentBlockId == Guid.Empty;
            var sourceIsList = _draggedSourceBlock is { IsListObject: true } sourceList &&
                               string.Equals(sourceList.ListKey, _dragCoordinator.SourceKey, StringComparison.OrdinalIgnoreCase);
            var canMovePageItem = targetPage.Id != _viewModel.SelectedPageId &&
                                  ((_dragCoordinator.IsBlockDrag && (sourceIsBlock || sourceIsStandaloneField)) ||
                                   (_dragCoordinator.IsListDrag && sourceIsList));

            if (!isPaletteBlock && !canMovePage && !canMovePageItem)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                ResetPageDropTargetVisual();
                return;
            }

            e.AcceptedOperation = DataPackageOperation.Copy;
            SetPageDropTargetVisual(sender, true);
        }
        catch (Exception exception)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            ResetPageDropTargetVisual();
            LogDragException("PageTab.DragOver", exception, sender);
        }
    }

    private void OnPageTabDragLeave(object? sender, DragEventArgs e)
    {
        StopDragAutoScroll(PageTabsScrollView);
        try
        {
            SetPageDropTargetVisual(sender, false);
        }
        catch (Exception exception)
        {
            LogDragException("PageTab.DragLeave", exception, sender);
        }
    }

    private void SetPageDropTargetVisual(object? sender, bool isTarget)
    {
        var target = GetPageTabBorder(sender);
        if (target is null)
            return;

        if (!isTarget)
        {
            if (ReferenceEquals(_activePageDropTarget, target))
                ResetPageDropTargetVisual();
            return;
        }

        if (ReferenceEquals(_activePageDropTarget, target))
            return;

        ResetPageDropTargetVisual();
        _activePageDropTarget = target;
        target.StrokeThickness = 2.5;
        target.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
        target.BackgroundColor = GetThemeColor("DragTargetBackground", "#E4F1EC");
    }

    private void ResetPageDropTargetVisual()
    {
        if (_activePageDropTarget is null)
            return;

        _activePageDropTarget.StrokeThickness = 1;
        _activePageDropTarget.Stroke = new SolidColorBrush(GetThemeColor("Gray200", "#E5E7EB"));
        _activePageDropTarget.BackgroundColor = Colors.Transparent;
        _activePageDropTarget = null;
    }

    private async void OnPageDrop(object? sender, DropEventArgs e)
    {
        BeginDropHandler();
        e.Handled = true;
        try
        {
            LogDrag("Page.Drop.Enter", sender);
            ResetPageDropTargetVisual();
            ResetDropTargetVisual();
            ResetTailDropZoneVisual();
            var dragText = await GetDragTextSafelyAsync(e);
            LogDrag("Page.Drop.Payload", sender, dragText);

            try
            {
                if (!_viewModel.IsStructureEditing ||
                    GetDropTargetBindingContext(sender) is not DynamicFormTemplatePage target)
                {
                    LogDrag("Page.Drop.Rejected", sender, "Structure editing disabled or target page missing");
                    return;
                }

                if (TryGetPaletteItem(e, dragText, out var paletteKind, out var paletteType, out _) &&
                    string.Equals(paletteKind, "block", StringComparison.Ordinal))
                {
                    e.Handled = true;
                    _viewModel.SelectPage(target.Id);
                    var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Ajouter", "Annuler", "Nouveau bloc");
                    if (name is not null)
                        await _viewModel.AddBlockAsync(name.Trim());
                    return;
                }

                if (TryGetGuid(e, dragText, "client-page-id", out var sourcePageId))
                {
                    if (!_dragCoordinator.CanTargetPage(target.Id) || sourcePageId != _dragCoordinator.SourceId)
                    {
                        LogDrag("Page.Drop.Rejected", sender, "Page source or target does not match the active drag session");
                        return;
                    }

                    e.Handled = true;
                    await _viewModel.MovePageToTargetAsync(sourcePageId, target.Id);
                    return;
                }

                if (TryGetListKey(e, dragText, out var sourceListKey))
                {
                    if (!_dragCoordinator.IsListDrag ||
                        !string.Equals(sourceListKey, _dragCoordinator.SourceKey, StringComparison.OrdinalIgnoreCase))
                    {
                        LogDrag("Page.Drop.Rejected", sender, "List source does not match the active drag session");
                        return;
                    }

                    e.Handled = true;
                    await _viewModel.MovePageItemToPageAsync(
                        "List", Guid.Empty, target.Id, objectKey: sourceListKey);
                    return;
                }

                if (TryGetGuid(e, dragText, "client-block-id", out var sourceBlockId))
                {
                    if (!_dragCoordinator.IsBlockDrag || sourceBlockId != _dragCoordinator.SourceId)
                    {
                        LogDrag("Page.Drop.Rejected", sender, "Block source does not match the active drag session");
                        return;
                    }

                    e.Handled = true;
                    await _viewModel.MovePageItemToPageAsync("Block", sourceBlockId, target.Id);
                    return;
                }

                if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                    TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockForField) &&
                    sourceBlockForField == Guid.Empty)
                {
                    if (!_dragCoordinator.IsBlockDrag || sourceFieldId != _dragCoordinator.SourceId)
                    {
                        LogDrag("Page.Drop.Rejected", sender, "Standalone field source does not match the active drag session");
                        return;
                    }

                    e.Handled = true;
                    await _viewModel.MovePageItemToPageAsync("Field", sourceFieldId, target.Id);
                }
            }
            catch (Exception exception)
            {
                LogDragException("Page.Drop", exception, sender);
                await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
            }
            finally
            {
                EndReorderDrag();
            }
                }
        finally
        {
            CompleteDropHandler();
        }
    }

    private void ShowAddElementSheet(DynamicRecordBlockItem? targetBlock)
    {
        if (!_viewModel.IsStructureEditing || IsReorderDragActive || _isAddingStructureItem)
            return;

        _insertTargetBlock = targetBlock;
        _isStandaloneFieldInsertion = false;
        StandaloneFieldSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        AddElementSheet.IsVisible = true;
    }

    private void OnInsertAfterBlockClicked(object? sender, EventArgs e)
    {
        var block = (sender as BindableObject)?.BindingContext as DynamicRecordBlockItem;
        if (block is null || block.IsSystemRequired)
            return;
        ShowAddElementSheet(block);
    }

    private void OnInsertAtPageEndClicked(object? sender, EventArgs e) =>
        ShowAddElementSheet(null);

    private void OnCloseAddSheetClicked(object? sender, EventArgs e)
    {
        AddElementSheet.IsVisible = false;
        _insertTargetBlock = null;
        _isStandaloneFieldInsertion = false;
    }

    private async void OnAddPageFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        AddElementSheet.IsVisible = false;
        await AddPageAsync();
    }

    private async Task AddPageAsync()
    {
        var title = await DisplayPromptAsync("Nouvelle page", "Nom de la page", "Ajouter", "Annuler");
        if (title is null) return;
        try
        {
            await _viewModel.AddPageAsync(title);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnAddFieldInBlockFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        _isStandaloneFieldInsertion = false;
        FieldPickerTitle.Text = "Ajouter un champ dans un bloc";

        if (_insertTargetBlock is null)
        {
            var eligibleBlocks = _viewModel.EditableDynamicBlocks
                .Where(block => !block.IsStandaloneGroup && !block.IsSystemRequired)
                .ToList();
            if (eligibleBlocks.Count == 0)
            {
                await DisplayAlertAsync("Aucun bloc disponible",
                    "Ajoutez d’abord un bloc ou choisissez un bloc existant pour y placer le champ.", "OK");
                return;
            }

            var labels = eligibleBlocks.Select((block, index) =>
                $"{index + 1}. {(string.IsNullOrWhiteSpace(block.Name) ? "Bloc sans titre" : block.Name)}").ToArray();
            var choice = await DisplayActionSheetAsync(
                "Choisissez le bloc qui contiendra le champ",
                "Annuler", null, labels);
            var selectedIndex = Array.FindIndex(labels, label => string.Equals(label, choice, StringComparison.Ordinal));
            if (selectedIndex < 0)
                return;

            _insertTargetBlock = eligibleBlocks[selectedIndex];
            var blockDisplayName = string.IsNullOrWhiteSpace(_insertTargetBlock.Name)
                ? "Bloc sans titre"
                : _insertTargetBlock.Name;
            if (!_insertTargetBlock.IsUnlocked)
            {
                if (!await DisplayAlertAsync("Déverrouiller le bloc ?",
                        $"Le bloc « {blockDisplayName} » est verrouillé. Le déverrouiller pour ajouter le champ ?",
                        "Déverrouiller", "Annuler"))
                {
                    _insertTargetBlock = null;
                    return;
                }

                await _viewModel.ToggleBlockLockAsync(_insertTargetBlock);
            }
        }

        AddElementSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        StandaloneFieldSheet.IsVisible = true;
    }

    private void OnAddStandaloneFieldFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        _isStandaloneFieldInsertion = true;
        FieldPickerTitle.Text = "Ajouter un champ autonome";
        AddElementSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        StandaloneFieldSheet.IsVisible = true;
    }

    private void OnAddListFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        _isStandaloneFieldInsertion = false;
        AddElementSheet.IsVisible = false;
        StandaloneFieldSheet.IsVisible = false;
        ListObjectSheet.IsVisible = true;
    }

    private void OnCloseObjectPickerSheetsClicked(object? sender, EventArgs e)
    {
        StandaloneFieldSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        AddElementSheet.IsVisible = false;
        _insertTargetBlock = null;
        _isStandaloneFieldInsertion = false;
    }

    private bool _isAddingStructureItem;
    private bool _isStandaloneFieldInsertion;

    private async void OnStandaloneFieldSelectedClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem || sender is not Button { BindingContext: FieldPaletteItem paletteItem })
            return;

        _isAddingStructureItem = true;
        try
        {
            var label = await DisplayPromptAsync(
                _isStandaloneFieldInsertion ? "Nouveau champ autonome" : "Nouveau champ dans le bloc",
                "Nom affiché sur la fiche (facultatif)",
                "Ajouter",
                "Annuler",
                initialValue: paletteItem.Label);

            if (label is null)
                return;

            if (_isStandaloneFieldInsertion)
            {
                string? anchorType = null;
                Guid? anchorId = null;
                if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
                {
                    anchorType = "Block";
                    anchorId = targetBlock.BlockDefinitionId;
                }
                else if (_insertTargetBlock is { IsStandaloneGroup: true } standaloneItem &&
                         standaloneItem.Fields.LastOrDefault() is { } standaloneField)
                {
                    anchorType = "Field";
                    anchorId = standaloneField.Id;
                }

                await _viewModel.AddStandaloneFieldAfterAsync(
                    paletteItem.Type, label.Trim(), anchorType, anchorId);
            }
            else if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
            {
                await _viewModel.AddFieldAsync(targetBlock, paletteItem.Type, label.Trim());
            }
            else
            {
                throw new InvalidOperationException("Choisissez d’abord le bloc qui doit contenir ce champ.");
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
        finally
        {
            _isAddingStructureItem = false;
            OnCloseObjectPickerSheetsClicked(this, EventArgs.Empty);
        }
    }

    private async void OnAddAgendaWidgetClicked(object? sender, EventArgs e) =>
        await AddListObjectFromSheetAsync("agenda-widget");

    private async void OnAddAgendaHistoryClicked(object? sender, EventArgs e) =>
        await AddListObjectFromSheetAsync("agenda");

    private async Task AddListObjectFromSheetAsync(string objectKey)
    {
        if (_isAddingStructureItem) return;
        _isAddingStructureItem = true;
        try
        {
            string? anchorType = null;
            Guid? anchorId = null;
            if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
            {
                anchorType = "Block";
                anchorId = targetBlock.BlockDefinitionId;
            }
            else if (_insertTargetBlock is { IsStandaloneGroup: true } standaloneItem &&
                     standaloneItem.Fields.FirstOrDefault() is { } standaloneField)
            {
                anchorType = "Field";
                anchorId = standaloneField.Id;
            }

            await _viewModel.AddListObjectAfterAsync(objectKey, anchorType, anchorId);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
        finally
        {
            _isAddingStructureItem = false;
            OnCloseObjectPickerSheetsClicked(this, EventArgs.Empty);
        }
    }

    private async void OnAddBlockFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        _isAddingStructureItem = true;
        try
        {
            var name = await DisplayPromptAsync(
                "Nouveau bloc", "Nom du bloc (facultatif)", "Créer", "Annuler", initialValue: string.Empty);
            if (name is null)
                return;

            string? anchorType = null;
            Guid? anchorId = null;
            if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
            {
                anchorType = "Block";
                anchorId = targetBlock.BlockDefinitionId;
            }
            else if (_insertTargetBlock is { IsStandaloneGroup: true } standaloneGroup &&
                     standaloneGroup.Fields.LastOrDefault() is { } lastStandaloneField)
            {
                anchorType = "Field";
                anchorId = lastStandaloneField.Id;
            }

            await _viewModel.AddBlockAfterAsync(name.Trim(), anchorType, anchorId);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
        finally
        {
            _isAddingStructureItem = false;
            OnCloseObjectPickerSheetsClicked(this, EventArgs.Empty);
        }
    }
    private async void OnMoveBlockClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordBlockItem block } && !block.IsStandaloneGroup)
            await MovePageItemAsync("Block", block.BlockDefinitionId, block.Name);
    }

    private async void OnMoveFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field }) return;
        var parent = _viewModel.FindBlock(field);
        if (parent is null) return;
        if (parent.IsStandaloneGroup)
        {
            await MovePageItemAsync("Field", field.Id, field.Label);
            return;
        }

        var otherFields = parent.Fields.Where(item => item.Id != field.Id).ToList();
        var choices = otherFields.Select((item, index) => $"Avant : {item.Label} ({index + 1})").Append("À la fin du bloc").ToArray();
        var selected = await DisplayActionSheetAsync($"Déplacer « {field.Label} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(selected) || selected == "Annuler") return;
        var selectedIndex = Array.IndexOf(choices, selected);
        if (selectedIndex < 0) return;
        var currentIndex = parent.Fields.IndexOf(field);
        var targetIndex = selected == "À la fin du bloc" ? parent.Fields.Count - 1 : selectedIndex;
        var offset = targetIndex - currentIndex;
        if (offset == 0) return;
        try { await _viewModel.MoveFieldAsync(parent, field, offset); }
        catch (Exception exception) { await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK"); }
    }

    private async Task MovePageItemAsync(string itemType, Guid itemId, string label)
    {
        var sourcePage = _viewModel.Pages.FirstOrDefault(page => page.Items.Any(item =>
            string.Equals(item.Type, itemType, StringComparison.OrdinalIgnoreCase) &&
            (itemType == "Block" ? item.BlockId == itemId : item.FieldId == itemId)));
        if (sourcePage is null) return;
        var pageChoices = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var pageOptions = pageChoices.Select((page, index) => $"{index + 1}. {page.Title}").ToArray();
        var selectedPageOption = await DisplayActionSheetAsync("Déplacer vers quelle page ?", "Annuler", null, pageOptions);
        var selectedPageIndex = Array.IndexOf(pageOptions, selectedPageOption);
        if (selectedPageIndex < 0) return;
        var targetPage = pageChoices[selectedPageIndex];
        var targetItems = targetPage.Items.OrderBy(item => item.DisplayOrder).Where(item =>
            !(targetPage.Id == sourcePage.Id &&
              string.Equals(item.Type, itemType, StringComparison.OrdinalIgnoreCase) &&
              (itemType == "Block" ? item.BlockId == itemId : item.FieldId == itemId))).ToList();
        var choices = targetItems.Select((item, index) =>
        {
            var title = item.Type == "Block"
                ? _viewModel.EditableDynamicBlocks.FirstOrDefault(block => block.BlockDefinitionId == item.BlockId)?.Name ?? "Bloc"
                : _viewModel.EditableDynamicBlocks.SelectMany(block => block.Fields).FirstOrDefault(field => field.Id == item.FieldId)?.Label ?? "Champ";
            return $"{index + 1}. Avant : {title}";
        }).Append($"{targetItems.Count + 1}. À la fin de la page").ToArray();

        // Collect the complete destination before changing anything. Cancelling either
        // picker therefore leaves the original layout untouched.
        var position = await DisplayActionSheetAsync($"Position de « {label} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(position) || position == "Annuler") return;
        var selectedIndex = Array.IndexOf(choices, position);
        if (selectedIndex < 0) return;

        if (selectedIndex == targetItems.Count)
        {
            if (targetPage.Id == sourcePage.Id)
                await _viewModel.MovePageItemToEndAsync(itemType, itemId);
            else
                await _viewModel.MovePageItemToPageAtAsync(itemType, itemId, targetPage.Id);
        }
        else
        {
            var target = targetItems[selectedIndex];
            var targetId = target.Type == "Block" ? target.BlockId : target.FieldId;
            if (targetId is not Guid id || id == Guid.Empty) return;
            if (targetPage.Id == sourcePage.Id)
                await _viewModel.MovePageItemOnSelectedPageAsync(itemType, itemId, target.Type, id);
            else
                await _viewModel.MovePageItemToPageAtAsync(itemType, itemId, targetPage.Id, target.Type, id);
        }

        _viewModel.SelectPage(targetPage.Id);
    }
    private async void OnAddBlockFromTemplateSheetClicked(object? sender, EventArgs e)
    {
        try
        {
            var templates = await _viewModel.GetBlockTemplatesAsync();
            if (templates.Count == 0)
            {
                await DisplayAlertAsync("Aucun modèle de bloc", "Enregistrez d’abord un bloc existant pour pouvoir le réutiliser.", "OK");
                return;
            }
            var choices = templates.Select((template, index) => new { Label = $"{template.Template.Name} — {template.Template.BlockName} ({index + 1})", Template = template }).ToList();
            var selected = await DisplayActionSheetAsync("Choisir un bloc enregistré", "Annuler", null, choices.Select(choice => choice.Label).ToArray());
            var choice = choices.FirstOrDefault(item => item.Label == selected);
            if (choice is null) return;
            string? anchorType = null;
            Guid? anchorId = null;
            if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
            {
                anchorType = "Block";
                anchorId = targetBlock.BlockDefinitionId;
            }
            else if (_insertTargetBlock is { IsStandaloneGroup: true } standaloneGroup && standaloneGroup.Fields.LastOrDefault() is { } lastField)
            {
                anchorType = "Field";
                anchorId = lastField.Id;
            }
            await _viewModel.AddBlockFromTemplateAfterAsync(choice.Template.Template.Id, anchorType, anchorId);
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }
    private async void OnAddBlockClicked(object? sender, EventArgs e)
    {
        var action = await DisplayActionSheetAsync(
            "Ajouter un bloc",
            "Annuler",
            null,
            "Créer de zéro",
            "Depuis un modèle");

        if (action == "Créer de zéro")
        {
            var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Ajouter", "Annuler");
            if (name is not null)
                await _viewModel.AddBlockAsync(name.Trim());
            return;
        }

        if (action != "Depuis un modèle") return;

        var templates = await _viewModel.GetBlockTemplatesAsync();
        if (templates.Count == 0)
        {
            await DisplayAlertAsync("Aucun modèle de bloc", "Créez d’abord un modèle depuis le bouton « Modèle » d’un bloc existant.", "OK");
            return;
        }

        var choices = templates.Select((template, index) => new
        {
            Label = $"{template.Template.Name} — {template.Template.BlockName} ({index + 1})",
            Template = template
        }).ToList();
        var selected = await DisplayActionSheetAsync(
            "Choisir un modèle de bloc",
            "Annuler",
            null,
            choices.Select(choice => choice.Label).ToArray());
        var choice = choices.FirstOrDefault(item => item.Label == selected);
        if (choice is not null)
            await _viewModel.AddBlockFromTemplateAsync(choice.Template.Template.Id);
    }

    private async void OnSaveBlockAsTemplateClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block }) return;

        var name = await DisplayPromptAsync(
            "Enregistrer le modèle de bloc",
            "Nom du modèle réutilisable",
            "Enregistrer",
            "Annuler",
            block.Name);
        if (string.IsNullOrWhiteSpace(name)) return;

        try
        {
            await _viewModel.SaveBlockAsTemplateAsync(block, name.Trim());
            await DisplayAlertAsync("Modèle enregistré", "Ce bloc est maintenant disponible dans « Depuis un modèle ».", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnDeleteBlockClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block } || block.IsStandaloneGroup ||
            !await DisplayAlertAsync("Supprimer le bloc", $"Supprimer « {block.Name} » ?", "Supprimer", "Annuler"))
        {
            return;
        }

        await _viewModel.DeleteBlockAsync(block);
    }

    private async void OnSaveStructureAsTemplateClicked(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync(
            "Sauvegarder comme modèle",
            "Nom du modèle réutilisable",
            "Sauvegarder",
            "Annuler",
            $"Fiche de {_viewModel.Identity}".Trim());
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        try
        {
            var savedTemplate = await _viewModel.SaveCurrentStructureAsTemplateAsync(name.Trim());
            var propagate = await DisplayAlertAsync(
                "Modèle sauvegardé",
                "Le modèle est disponible. Voulez-vous maintenant l’appliquer à plusieurs autres contacts ?",
                "Choisir les contacts",
                "Plus tard");
            if (propagate)
            {
                var selectionPage = _selectionPageFactory.Create(savedTemplate.Template, _viewModel.ClientId);
                await Navigation.PushModalAsync(new NavigationPage(selectionPage));
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK");
        }
    }

    private async void OnAddStandaloneFieldClicked(object? sender, EventArgs e)
    {
        var fieldTypes = new Dictionary<string, FieldType>
        {
            ["Texte court"] = FieldType.ShortText,
            ["Texte long"] = FieldType.LongText,
            ["Nombre"] = FieldType.Number,
            ["Date"] = FieldType.Date,
            ["Téléphone"] = FieldType.Phone,
            ["Adresse"] = FieldType.Address,
            ["Email"] = FieldType.Email,
            ["URL"] = FieldType.Url,
            ["Case à cocher"] = FieldType.Checkbox,
            ["Liste déroulante"] = FieldType.Dropdown,
            ["Commentaire"] = FieldType.Comment,
            ["Document"] = FieldType.Document,
        };
        var selectedType = await DisplayActionSheetAsync("Quel type de champ ajouter ?", "Annuler", null, fieldTypes.Keys.ToArray());
        if (selectedType is null || !fieldTypes.TryGetValue(selectedType, out var fieldType))
            return;

        var label = await DisplayPromptAsync(
            "Nom du champ",
            "Ce nom sera affiché sur la fiche",
            "Ajouter",
            "Annuler");
        if (label is null)
            return;

        await _viewModel.AddStandaloneFieldAsync(fieldType, label.Trim());
    }

    private void OnAddFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block } || block.IsStandaloneGroup)
            return;

        if (!block.IsUnlocked)
            return;

        // Reuse the same field palette as the structure editor. The target block
        // is carried as context so selecting an item creates a nested field.
        _insertTargetBlock = block;
        StandaloneFieldSheet.IsVisible = true;
    }

    private async void OnFieldOptionsUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is not Entry { BindingContext: DynamicRecordFieldItem field }) return;
        try
        {
            await _viewModel.UpdateFieldOptionsAsync(field, field.OptionsText);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Options invalides", exception.Message, "OK");
        }
    }

    private async void OnDeleteFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field })
        {
            return;
        }

        var block = _viewModel.FindBlock(field);
        if (block is null || !await DisplayAlertAsync("Supprimer l’objet", $"Supprimer « {field.Label} » ?", "Supprimer", "Annuler"))
            return;

        if (block.IsStandaloneGroup)
            await _viewModel.DeleteStandaloneFieldAsync(field);
        else
            await _viewModel.DeleteFieldAsync(block, field);
    }


    private void OnBlockDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("Block.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing ||
                GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem block)
            {
                e.Cancel = true;
                LogDrag("Block.Cancelled", sender, "Structure editing disabled or block binding missing");
                return;
            }

            if (block.IsStandaloneGroup || block.IsSystemRequired)
            {
                e.Cancel = true;
                LogDrag("Block.Cancelled", sender, "Standalone fields use their own drag handler");
                return;
            }

            _draggedSourceBlock = block;

            // Keep the native Android DragStarting callback lightweight. Activating
            // every insertion zone and making every editor control input-transparent
            // here forces a full dynamic-page re-layout before StartDragAndDrop returns.
            // Prepare the payload first and defer those visual changes until the native
            // drag-start handshake has had time to complete.
            _dragCoordinator.Begin(StructureEditorEngine.DragKind.Block, block.BlockDefinitionId);
            LogDrag("Session.Begin.NativeReady", sender, $"Kind=Block; Source={block.BlockDefinitionId}");

            e.Data.Text = $"UltimateManager|block|{block.BlockDefinitionId}";
            e.Data.Properties["client-block-id"] = block.BlockDefinitionId.ToString();
            LogDrag("Block.Prepared", sender, e.Data.Text);

            var sourceId = block.BlockDefinitionId;
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(120), () =>
                RunDelayedDragVisualActivation("Block.VisualsActivated", () =>
                {
                    if (!_dragCoordinator.IsBlockDrag || _dragCoordinator.SourceId != sourceId)
                        return;
                    block.IsDragSource = true;
                    IsBlockDragActive = true;
                    IsFieldDragActive = false;
                    RefreshNoOpInsertionSlots();
                    IsReorderDragActive = true;
                    LogDrag("Session.Begin.VisualsActivated", sender);
                }));
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("Block.Start", exception, sender);
            try { EndReorderDrag(); }
            catch (Exception cleanupException) { LogDragException("Block.Start.Cleanup", cleanupException, sender); }
        }
    }

    private void OnListDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("List.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing || _dragCoordinator.IsActive ||
                GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem { IsListObject: true, ListKey: not null } item)
            {
                e.Cancel = true;
                LogDrag("List.Cancelled", sender, "Structure editing disabled, drag already active, or list binding missing");
                return;
            }

            _draggedSourceBlock = item;
            _draggedSourceField = null;
            _draggedFieldParentBlockId = Guid.Empty;
            _dragCoordinator.Begin(StructureEditorEngine.DragKind.List, Guid.Empty, sourceKey: item.ListKey);
            e.Data.Text = $"UltimateManager|list|{item.ListKey}";
            e.Data.Properties["client-list-key"] = item.ListKey;
            LogDrag("List.Prepared", sender, e.Data.Text);

            var sourceKey = item.ListKey;
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(120), () =>
                RunDelayedDragVisualActivation("List.VisualsActivated", () =>
                {
                    if (!_dragCoordinator.IsListDrag ||
                        !string.Equals(_dragCoordinator.SourceKey, sourceKey, StringComparison.OrdinalIgnoreCase))
                        return;
                    item.IsDragSource = true;
                    IsBlockDragActive = true;
                    IsFieldDragActive = false;
                    IsReorderDragActive = true;
                    LogDrag("Session.Begin.ListVisualsActivated", sender);
                }));
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("List.Start", exception, sender);
            try { EndReorderDrag(); }
            catch (Exception cleanupException) { LogDragException("List.Start.Cleanup", cleanupException, sender); }
        }
    }

    private async void OnBlockDrop(object? sender, DropEventArgs e)
    {
        BeginDropHandler();
        e.Handled = true;
        try
        {
            LogDrag("Block.Drop.Enter", sender);
            ResetDropTargetVisual();
            ResetTailDropZoneVisual();
            var dragText = await GetDragTextSafelyAsync(e);
            LogDrag("Block.Drop.Payload", sender, dragText);
            if (!_viewModel.IsStructureEditing) { LogDrag("Block.Drop.Rejected", sender, "Structure editing disabled"); EndReorderDrag(); return; }
            if (GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem target || target.IsSystemRequired ||
                (!_dragCoordinator.IsActive && !target.IsDropTargetEnabled) ||
                (_dragCoordinator.IsActive &&
                 !(target.IsListObject
                     ? _dragCoordinator.CanTargetList(target.ListKey)
                     : _dragCoordinator.CanTargetBlock(
                         target.BlockDefinitionId,
                         target.Fields.FirstOrDefault()?.Id ?? Guid.Empty,
                         target.IsStandaloneGroup))))
            {
                EndReorderDrag();
                return;
            }

            if (!TryResolveInsertionEdge(sender, e, out var insertAfter))
            {
                EndReorderDrag();
                return;
            }

            try
            {
                if (TryGetPaletteItem(e, dragText, out var paletteKind, out var paletteType, out _) && paletteKind == "field")
                {
                    e.Handled = true;
                    if (!target.IsStandaloneGroup)
                        await _viewModel.AddFieldAsync(target, paletteType, string.Empty);
                    return;
                }

                if (TryGetListKey(e, dragText, out var sourceListKey))
                {
                    if (!_dragCoordinator.IsListDrag ||
                        !string.Equals(sourceListKey, _dragCoordinator.SourceKey, StringComparison.OrdinalIgnoreCase))
                        return;

                    e.Handled = true;
                    if (target.IsListObject)
                    {
                        await _viewModel.MovePageItemOnSelectedPageAsync(
                            "List", Guid.Empty, "List", Guid.Empty, placeAfter: insertAfter,
                            sourceObjectKey: sourceListKey, targetObjectKey: target.ListKey);
                    }
                    else if (target.IsStandaloneGroup)
                    {
                        var anchorField = target.Fields.FirstOrDefault();
                        if (anchorField is not null)
                            await _viewModel.MovePageItemOnSelectedPageAsync(
                                "List", Guid.Empty, "Field", anchorField.Id, placeAfter: insertAfter,
                                sourceObjectKey: sourceListKey);
                    }
                    else
                    {
                        await _viewModel.MovePageItemOnSelectedPageAsync(
                            "List", Guid.Empty, "Block", target.BlockDefinitionId, placeAfter: insertAfter,
                            sourceObjectKey: sourceListKey);
                    }
                    return;
                }

                // A standalone field is a page-level item and is moved like a block.
                if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                    TryGetGuid(e, dragText, "client-field-block-id", out var sourceParentId))
                {
                    if (sourceParentId != Guid.Empty || !_dragCoordinator.IsBlockDrag ||
                        sourceFieldId != _dragCoordinator.SourceId)
                        return;

                    var sourceField = _viewModel.EditableDynamicBlocks
                        .Where(block => block.IsStandaloneGroup)
                        .SelectMany(block => block.Fields)
                        .FirstOrDefault(field => field.Id == sourceFieldId);
                    if (sourceField is null)
                        return;

                    e.Handled = true;
                    if (target.IsListObject)
                    {
                        await _viewModel.MovePageItemOnSelectedPageAsync(
                            "Field", sourceField.Id, "List", Guid.Empty, placeAfter: insertAfter,
                            targetObjectKey: target.ListKey);
                    }
                    else if (target.IsStandaloneGroup)
                    {
                        var targetField = target.Fields.FirstOrDefault();
                        if (targetField is not null && targetField.Id != sourceField.Id)
                            await _viewModel.MovePageItemOnSelectedPageAsync(
                                "Field", sourceField.Id, "Field", targetField.Id, placeAfter: insertAfter);
                    }
                    else
                    {
                        await _viewModel.MovePageItemOnSelectedPageAsync(
                            "Field", sourceField.Id, "Block", target.BlockDefinitionId, placeAfter: insertAfter);
                    }
                    return;
                }

                if (!TryGetGuid(e, dragText, "client-block-id", out var sourceId) ||
                    !_dragCoordinator.IsBlockDrag || sourceId != _dragCoordinator.SourceId)
                    return;

                e.Handled = true;
                var source = _viewModel.EditableDynamicBlocks
                    .FirstOrDefault(block => !block.IsStandaloneGroup && block.BlockDefinitionId == sourceId);
                if (source is null || source == target)
                    return;

                if (target.IsListObject)
                {
                    await _viewModel.MovePageItemOnSelectedPageAsync(
                        "Block", source.BlockDefinitionId, "List", Guid.Empty, placeAfter: insertAfter,
                        targetObjectKey: target.ListKey);
                }
                else if (target.IsStandaloneGroup)
                {
                    var anchorField = target.Fields.FirstOrDefault();
                    if (anchorField is null) return;
                    await _viewModel.MovePageItemOnSelectedPageAsync(
                        "Block", source.BlockDefinitionId, "Field", anchorField.Id, placeAfter: insertAfter);
                }
                else
                {
                    await _viewModel.MoveBlockOnSelectedPageAsync(
                        source.BlockDefinitionId,
                        target.BlockDefinitionId,
                        placeAfter: insertAfter);
                }
            }
            catch (Exception exception)
            {
                LogDragException("Block.Drop", exception, sender);
                await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
            }
            finally
            {
                LogDrag("Block.Drop.Finally", sender);
                EndReorderDrag();
            }
                }
        finally
        {
            CompleteDropHandler();
        }
    }

    private async void OnFieldDrop(object? sender, DropEventArgs e)
    {
        BeginDropHandler();
        e.Handled = true;
        try
        {
            LogDrag("Field.Drop.Enter", sender);
            ResetDropTargetVisual();
            ResetInsertionZoneVisual();
            var dragText = await GetDragTextSafelyAsync(e);
            LogDrag("Field.Drop.Payload", sender, dragText);

            try
            {
                if (!_viewModel.IsStructureEditing ||
                    GetDropTargetBindingContext(sender) is not DynamicRecordFieldItem targetField ||
                    targetField.IsStructureProtected ||
                    (!_dragCoordinator.IsActive && !targetField.IsDropTargetEnabled) ||
                    !_dragCoordinator.CanTargetField(targetField.Id, targetField.Definition.BlockDefinitionId))
                {
                    LogDrag("Field.Drop.Rejected", sender, "Structure editing disabled or invalid field target");
                    return;
                }

                if (!TryGetGuid(e, dragText, "client-field-id", out var sourceId) ||
                    !TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockId) ||
                    !_dragCoordinator.IsFieldDrag ||
                    sourceId != _dragCoordinator.SourceId ||
                    sourceBlockId != _dragCoordinator.ParentBlockId)
                {
                    LogDrag("Field.Drop.Rejected", sender, "Source field payload does not match the active drag session");
                    return;
                }

                var sourceField = _viewModel.EditableDynamicBlocks
                    .SelectMany(block => block.Fields)
                    .FirstOrDefault(field => field.Id == sourceId);
                var sourceBlock = sourceField is null ? null : _viewModel.FindBlock(sourceField);
                var targetBlock = _viewModel.FindBlock(targetField);

                if (sourceField is null || sourceBlock is null || targetBlock is null ||
                    sourceBlock.IsStandaloneGroup || targetBlock.IsStandaloneGroup ||
                    sourceBlock.BlockDefinitionId != sourceBlockId ||
                    sourceBlock.BlockDefinitionId != targetBlock.BlockDefinitionId ||
                    sourceBlock.BlockDefinitionId != _draggedFieldParentBlockId ||
                    ReferenceEquals(sourceField, targetField))
                {
                    LogDrag("Field.Drop.Rejected", sender, "Source and target must belong to the same block");
                    return;
                }

                var sourceIndex = targetBlock.Fields.IndexOf(sourceField);
                var targetIndex = targetBlock.Fields.IndexOf(targetField);
                if (sourceIndex < 0 || targetIndex < 0)
                {
                    LogDrag("Field.Drop.Rejected", sender, "Source or target index not found");
                    return;
                }

                // All sibling insertion math lives in the shared engine so
                // contact and appointment structure edits follow the same rules.
                if (_dragCoordinator.TryGetFieldInsertionIndex(
                    sourceIndex, targetIndex, targetBlock.Fields.Count, out var insertionIndex))
                {
                    e.Handled = true;
                    LogDrag("Field.Drop.Move", sender,
                        $"Source={sourceField.Id}; Target={targetField.Id}; From={sourceIndex}; To={insertionIndex}");
                    await _viewModel.MoveFieldToIndexAsync(targetBlock, sourceField, insertionIndex);
                }
                else
                {
                    e.Handled = true;
                    LogDrag("Field.Drop.NoOpOrInvalid", sender,
                        $"Source={sourceField.Id}; Target={targetField.Id}; From={sourceIndex}; TargetIndex={targetIndex}");
                }
            }
            catch (Exception exception)
            {
                LogDragException("Field.Drop", exception, sender);
                await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
            }
            finally
            {
                LogDrag("Field.Drop.Finally", sender);
                EndReorderDrag();
            }
                }
        finally
        {
            CompleteDropHandler();
        }
    }

    private void ScheduleFieldDragVisualActivation(
        DynamicRecordFieldItem field,
        DynamicRecordBlockItem block,
        bool isStandalone,
        Guid parentBlockId,
        object? sender)
    {
        var sourceId = field.Id;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(120), () =>
            RunDelayedDragVisualActivation(
                isStandalone ? "StandaloneField.VisualsActivated" : "Field.VisualsActivated",
                () =>
                {
                    if (_dropHandlerDepth > 0 ||
                        !_dragCoordinator.IsActive ||
                        _dragCoordinator.SourceId != sourceId ||
                        _dragCoordinator.IsBlockDrag != isStandalone ||
                        _dragCoordinator.IsFieldDrag == isStandalone ||
                        _dragCoordinator.ParentBlockId != parentBlockId)
                        return;

                    field.IsDragSource = true;
                    if (isStandalone)
                    {
                        block.IsDragSource = true;
                        foreach (var standaloneBlock in _viewModel.EditableDynamicBlocks.Where(item => item.IsStandaloneGroup))
                            SetFieldDropScope(standaloneBlock, true);
                        IsBlockDragActive = false;
                        IsFieldDragActive = true;
                    }
                    else
                    {
                        _draggedFieldScopeBlock = block;
                        block.IsFieldDropScopeActive = false;
                        ClearTrackedReorderTargets();
                        SetFieldDropScope(block, true);
                        SetBlockFieldEndDropTarget(block, true);
                        IsBlockDragActive = false;
                        IsFieldDragActive = true;
                    }

                    RefreshNoOpInsertionSlots();
                    IsReorderDragActive = true;
                    LogDrag(isStandalone ? "StandaloneField.VisualsActivated" : "Field.VisualsActivated", sender);
                }));
    }

    private void RunDelayedDragVisualActivation(string stage, Action activate)
    {
        if (!_isPageActive || !_dragCoordinator.IsActive)
            return;

        try
        {
            activate();
        }
        catch (Exception exception)
        {
            LogDragException(stage, exception);
            EndReorderDrag();
        }
    }

    private void OnFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("Field.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing || _dragCoordinator.IsActive)
            {
                e.Cancel = true;
                LogDrag("Field.Cancelled", sender, "Structure editing disabled or another drag is active");
                return;
            }

            if (GetDropTargetBindingContext(sender) is not DynamicRecordFieldItem field ||
                field.IsStructureProtected)
            {
                e.Cancel = true;
                LogDrag("Field.Cancelled", sender, "Field binding missing");
                return;
            }

            var block = _viewModel.FindBlock(field);
            if (block is null)
            {
                e.Cancel = true;
                LogDrag("Field.Cancelled", sender, $"Parent block not found for field {field.Id}");
                return;
            }

            var isStandalone = block.IsStandaloneGroup;
            var parentBlockId = isStandalone ? Guid.Empty : block.BlockDefinitionId;
            _draggedSourceField = field;
            _draggedSourceBlock = isStandalone ? block : null;
            _draggedFieldScopeBlock = null;
            _draggedFieldParentBlockId = parentBlockId;

            _dragCoordinator.Begin(
                isStandalone ? StructureEditorEngine.DragKind.Block : StructureEditorEngine.DragKind.Field,
                field.Id,
                parentBlockId);
            LogDrag("Session.Begin.NativeReady", sender,
                $"Kind={(isStandalone ? "StandaloneField" : "Field")}; Source={field.Id}; Parent={parentBlockId}");

            e.Data.Text = $"UltimateManager|field|{field.Id}|{parentBlockId}";
            e.Data.Properties["client-field-id"] = field.Id.ToString();
            e.Data.Properties["client-field-block-id"] = parentBlockId.ToString();
            LogDrag(isStandalone ? "StandaloneField.Prepared" : "Field.Prepared", sender, e.Data.Text);

            ScheduleFieldDragVisualActivation(field, block, isStandalone, parentBlockId, sender);
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("Field.Start", exception, sender);
            try { EndReorderDrag(); }
            catch (Exception cleanupException) { LogDragException("Field.Start.Cleanup", cleanupException, sender); }
        }
    }

    private void OnStandaloneFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        LogDrag("StandaloneField.Start", sender);
        try
        {
            if (!_viewModel.IsStructureEditing || _dragCoordinator.IsActive ||
                GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem { IsStandaloneGroup: true, Fields.Count: > 0 } item)
            {
                e.Cancel = true;
                LogDrag("StandaloneField.Cancelled", sender, "Structure editing disabled, drag already active, or standalone field missing");
                return;
            }

            var field = item.Fields[0];
            _draggedSourceBlock = item;
            _draggedSourceField = field;
            _draggedFieldScopeBlock = null;
            _draggedFieldParentBlockId = Guid.Empty;
            _dragCoordinator.Begin(StructureEditorEngine.DragKind.Block, field.Id);
            e.Data.Text = $"UltimateManager|field|{field.Id}|{Guid.Empty}";
            e.Data.Properties["client-field-id"] = field.Id.ToString();
            e.Data.Properties["client-field-block-id"] = Guid.Empty.ToString();
            LogDrag("StandaloneField.Prepared", sender, e.Data.Text);

            ScheduleFieldDragVisualActivation(field, item, isStandalone: true, parentBlockId: Guid.Empty, sender: sender);
        }
        catch (Exception exception)
        {
            e.Cancel = true;
            LogDragException("StandaloneField.Start", exception, sender);
            try { EndReorderDrag(); }
            catch (Exception cleanupException) { LogDragException("StandaloneField.Start.Cleanup", cleanupException, sender); }
        }
    }

    private void OnReorderDropCompleted(object? sender, DropCompletedEventArgs e)
    {
        LogDrag("DropCompleted", sender);
        if (_dropHandlerDepth > 0)
        {
            LogDrag("DropCompleted.Deferred", sender, $"ActiveDropHandlers={_dropHandlerDepth}");
            return;
        }

        try { EndReorderDrag(); }
        catch (Exception exception) { LogDragException("DropCompleted.Cleanup", exception, sender); }
    }

    private void BeginDropHandler() => _dropHandlerDepth++;

    private void CompleteDropHandler()
    {
        if (_dropHandlerDepth > 0)
            _dropHandlerDepth--;

        if (_dropHandlerDepth == 0)
            EndReorderDragCore();
    }

    private async Task<string> GetDragTextSafelyAsync(DropEventArgs e)
    {
        try
        {
            return await e.Data.GetTextAsync() ?? string.Empty;
        }
        catch (Exception exception)
        {
            LogDragException("Payload.GetTextAsync", exception);
            // Android may invalidate the native drag payload when a gesture is
            // cancelled or the target view is recycled. Treat it as a cancelled
            // drop instead of allowing an async-void event to crash the app.
            return string.Empty;
        }
    }

    private static bool TryGetPaletteItem(
        DropEventArgs e,
        string? dragText,
        out string kind,
        out FieldType type,
        out string label)
    {
        var hasKind = e.Data.Properties.TryGetValue("palette-item-kind", out var rawKind);
        var hasType = e.Data.Properties.TryGetValue("palette-field-type", out var rawType);
        var hasLabel = e.Data.Properties.TryGetValue("palette-field-label", out var rawLabel);

        if (!DragPayloadParser.TryGetPalette(
                dragText,
                hasKind,
                rawKind?.ToString(),
                hasType,
                rawType?.ToString(),
                hasLabel,
                rawLabel?.ToString(),
                out kind,
                out var fieldType,
                out label))
        {
            type = default;
            return false;
        }

        if (kind == "block")
        {
            type = default;
            return true;
        }

        if (!Enum.TryParse(fieldType, ignoreCase: true, out type) ||
            !Enum.IsDefined(typeof(FieldType), type))
        {
            kind = string.Empty;
            type = default;
            label = string.Empty;
            return false;
        }

        return true;
    }

    private static bool TryGetGuid(DropEventArgs e, string? dragText, string key, out Guid value)
    {
        var hasProperty = e.Data.Properties.TryGetValue(key, out var raw);
        // When Android omits custom properties, use the typed portable payload.
        // If both representations exist, reject malformed or conflicting values.
        return DragPayloadParser.TryGetGuid(
            dragText, key, hasProperty, raw?.ToString(), out value);
    }

    private static bool TryGetListKey(DropEventArgs e, string? dragText, out string listKey)
    {
        var hasProperty = e.Data.Properties.TryGetValue("client-list-key", out var raw);
        return DragPayloadParser.TryGetString(
            dragText, "client-list-key", hasProperty, raw?.ToString(), out listKey);
    }

    private void OnReorderSurfaceDrop(object? sender, DropEventArgs e)
    {
        LogDrag("Surface.Drop", sender, "No-op surface drop");
        try { EndReorderDrag(); }
        catch (Exception exception) { LogDragException("Surface.Drop.Cleanup", exception, sender); }
    }

    private bool IsNoOpInsertionTarget(object? sender, DragEventArgs e)
    {
        if (!TryResolveInsertionEdge(sender, e, out var insertAfter))
            return false;

        var context = GetDropTargetBindingContext(sender);
        if (IsFieldDragActive && context is DynamicRecordFieldItem targetField)
        {
            var source = _viewModel.EditableDynamicBlocks.SelectMany(block => block.Fields)
                .FirstOrDefault(field => field.Id == _dragCoordinator.SourceId);
            if (source is null) return false;
            var sourceBlock = _viewModel.FindBlock(source);
            var fieldTargetBlock = _viewModel.FindBlock(targetField);
            if (sourceBlock is null || fieldTargetBlock is null ||
                sourceBlock.BlockDefinitionId != fieldTargetBlock.BlockDefinitionId)
                return false;

            var sourceIndex = fieldTargetBlock.Fields.IndexOf(source);
            var targetIndex = fieldTargetBlock.Fields.IndexOf(targetField);
            if (sourceIndex < 0 || targetIndex < 0) return false;
            return !_dragCoordinator.TryGetSiblingInsertionIndex(
                sourceIndex, targetIndex, fieldTargetBlock.Fields.Count, insertAfter, out _);
        }

        if (IsBlockDragActive && context is DynamicRecordBlockItem targetBlock &&
            _dragCoordinator.IsBlockDrag && !_dragCoordinator.IsFieldDrag)
        {
            var blocks = _viewModel.EditableDynamicBlocks
                .Where(block => !block.IsStandaloneGroup)
                .ToList();
            var source = blocks.FirstOrDefault(block => block.BlockDefinitionId == _dragCoordinator.SourceId);
            if (source is null || targetBlock.IsStandaloneGroup ||
                source.BlockDefinitionId == targetBlock.BlockDefinitionId)
                return source is not null && source.BlockDefinitionId == targetBlock.BlockDefinitionId;

            var sourceIndex = blocks.IndexOf(source);
            var targetIndex = blocks.IndexOf(targetBlock);
            if (targetIndex < 0 || sourceIndex < 0) return false;
            return !_dragCoordinator.TryGetSiblingInsertionIndex(
                sourceIndex, targetIndex, blocks.Count, insertAfter, out _);
        }

        return false;
    }

    private void OnInsertionZoneDragOver(object? sender, DragEventArgs e)
    {
        UpdateDragAutoScroll(e, ClientEditScrollView, horizontal: false);
        try
        {
            if (!_viewModel.IsStructureEditing)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            var targetContext = GetDropTargetBindingContext(sender);
            LogDragOverTarget("Insertion.DragOver", sender);
            if (IsNoOpInsertionTarget(sender, e))
            {
                e.AcceptedOperation = DataPackageOperation.None;

                // A pointer can cross directly from one insertion zone to another
                // without MAUI delivering DragLeave for the previous zone. Clear
                // the previously highlighted insertion target unconditionally.
                ResetInsertionZoneVisual();
                if (_activeBlockInsertionTarget is not null)
                    _activeBlockInsertionTarget.IsReorderTarget = false;
                if (_activeFieldInsertionTarget is not null)
                    _activeFieldInsertionTarget.IsReorderTarget = false;
                _activeBlockInsertionTarget = null;
                _activeFieldInsertionTarget = null;

                if (GetDropTargetElement(sender) is Grid invalidZone)
                    SetNoOpInsertionZoneVisual(invalidZone);
                if (targetContext is DynamicRecordBlockItem invalidBlock)
                    invalidBlock.IsReorderTarget = false;
                if (targetContext is DynamicRecordFieldItem invalidField)
                    invalidField.IsReorderTarget = false;
                return;
            }
            if (IsBlockDragActive &&
                (targetContext is not DynamicRecordBlockItem targetBlock ||
                 (!_dragCoordinator.IsActive && !targetBlock.IsDropTargetEnabled) ||
                 (_dragCoordinator.IsActive &&
                  !(targetBlock.IsListObject
                      ? _dragCoordinator.CanTargetList(targetBlock.ListKey)
                      : _dragCoordinator.CanTargetBlock(
                          targetBlock.BlockDefinitionId,
                          targetBlock.Fields.FirstOrDefault()?.Id ?? Guid.Empty,
                          targetBlock.IsStandaloneGroup)))))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            if (IsFieldDragActive &&
                (targetContext is not DynamicRecordFieldItem targetField ||
                 (!_dragCoordinator.IsActive && !targetField.IsDropTargetEnabled) ||
                 !_dragCoordinator.CanTargetField(targetField.Id, targetField.Definition.BlockDefinitionId)))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            e.AcceptedOperation = DataPackageOperation.Copy;
            if (GetDropTargetElement(sender) is Grid validZone)
                validZone.Opacity = 1;
            if (targetContext is DynamicRecordBlockItem activeBlock)
            {
                if (!ReferenceEquals(_activeBlockInsertionTarget, activeBlock))
                {
                    if (_activeBlockInsertionTarget is not null) _activeBlockInsertionTarget.IsReorderTarget = false;
                    _activeBlockInsertionTarget = activeBlock;
                    activeBlock.IsReorderTarget = true;
                }
            }
            else if (targetContext is DynamicRecordFieldItem activeField)
            {
                if (!ReferenceEquals(_activeFieldInsertionTarget, activeField))
                {
                    if (_activeFieldInsertionTarget is not null) _activeFieldInsertionTarget.IsReorderTarget = false;
                    _activeFieldInsertionTarget = activeField;
                    activeField.IsReorderTarget = true;
                }
            }

            if (GetDropTargetElement(sender) is Grid zone &&
                !ReferenceEquals(_activeInsertionZone, zone))
            {
                ResetInsertionZoneVisual();
                _activeInsertionZone = zone;
                if (GetInsertionIndicator(zone) is Border indicator)
                {
                    indicator.BackgroundColor = GetThemeColor("Accent", "#176B57");
                    indicator.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
                    indicator.StrokeThickness = 2;
                    indicator.Opacity = 1;
                    indicator.ScaleY = 1;
                    if (indicator.Content is Label label)
                    {
                        label.Text = "✓";
                        label.TextColor = GetThemeColor("OnAccent", "#FFFFFF");
                    }
                }
            }
        }
        catch (Exception exception)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            LogDragException("Insertion.DragOver", exception, sender);
        }
    }

    private void OnInsertionZoneDragLeave(object? sender, DragEventArgs e)
    {
        StopDragAutoScroll(ClientEditScrollView);
        try
        {
            LogDragOverTarget("Insertion.DragLeave", sender);
            var context = GetDropTargetBindingContext(sender);
            if (context is DynamicRecordBlockItem block && ReferenceEquals(_activeBlockInsertionTarget, block))
            {
                block.IsReorderTarget = false;
                _activeBlockInsertionTarget = null;
            }
            else if (context is DynamicRecordFieldItem field && ReferenceEquals(_activeFieldInsertionTarget, field))
            {
                field.IsReorderTarget = false;
                _activeFieldInsertionTarget = null;
            }
            SetDropTargetVisual(sender, false, false);
            if (GetDropTargetElement(sender) is Grid zone)
            {
                zone.Opacity = 1;
                if (ReferenceEquals(_activeInsertionZone, zone))
                    ResetInsertionZoneVisual();
            }
        }
        catch (Exception exception)
        {
            LogDragException("Insertion.DragLeave", exception, sender);
        }
    }

    private void SetNoOpInsertionZoneVisual(Grid zone)
    {
        if (!ReferenceEquals(_inactiveInsertionZone, zone))
            ResetNoOpInsertionZoneVisual();

        _inactiveInsertionZone = zone;
        zone.Opacity = 0.48;
        if (GetInsertionIndicator(zone) is Border indicator)
        {
            indicator.BackgroundColor = Color.FromArgb("#E1E3E6");
            indicator.Stroke = new SolidColorBrush(Color.FromArgb("#9AA0A6"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "—";
                label.TextColor = Color.FromArgb("#73777D");
            }
        }
    }

    private void ResetNoOpInsertionZoneVisual()
    {
        if (_inactiveInsertionZone is null)
            return;

        var zone = _inactiveInsertionZone;
        _inactiveInsertionZone = null;
        zone.Opacity = 1;
        if (GetInsertionIndicator(zone) is Border indicator)
        {
            indicator.BackgroundColor = GetThemeColor("DragTargetBackground", "#E4F1EC");
            indicator.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "↕";
                label.TextColor = GetThemeColor("DragTargetBorder", "#176B57");
            }
        }
    }

    private void ResetInsertionZoneVisual()
    {
        ResetNoOpInsertionZoneVisual();
        if (_activeInsertionZone is null) return;
        var zone = _activeInsertionZone;
        _activeInsertionZone = null;
        if (GetInsertionIndicator(zone) is Border indicator)
        {
            indicator.BackgroundColor = GetThemeColor("DragTargetBackground", "#E4F1EC");
            indicator.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            indicator.ScaleY = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "↕";
                label.TextColor = GetThemeColor("DragTargetBorder", "#176B57");
            }
        }
    }

    private void AnimateInsertionPlaceholder(Grid zone, double targetHeight)
    {
        const string animationName = "InsertionPlaceholder";
        zone.AbortAnimation(animationName);
        var startHeight = Math.Max(0, zone.HeightRequest);
        var animation = new Animation(value => zone.HeightRequest = value, startHeight, targetHeight);
        animation.Commit(zone, animationName, rate: 16, length: 130, easing: Easing.CubicOut);
    }

    private static Border? GetInsertionIndicator(Grid zone) =>
        zone.Children.OfType<Border>().FirstOrDefault(child => child.AutomationId == "InsertionIndicator" ||
            child.HeightRequest == 3);

    private void OnDropTargetDragOver(object? sender, DragEventArgs e)
    {
        UpdateDragAutoScroll(e, ClientEditScrollView, horizontal: false);
        try
        {
            if (!_viewModel.IsStructureEditing)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            var targetContext = GetDropTargetBindingContext(sender);
            LogDragOverTarget("Target.DragOver", sender);
            if (IsNoOpInsertionTarget(sender, e))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                SetDropTargetVisual(sender, false, false);
                return;
            }

            if (IsBlockDragActive &&
                (targetContext is not DynamicRecordBlockItem targetBlock ||
                 (!_dragCoordinator.IsActive && !targetBlock.IsDropTargetEnabled) ||
                 (_dragCoordinator.IsActive &&
                  !(targetBlock.IsListObject
                      ? _dragCoordinator.CanTargetList(targetBlock.ListKey)
                      : _dragCoordinator.CanTargetBlock(
                          targetBlock.BlockDefinitionId,
                          targetBlock.Fields.FirstOrDefault()?.Id ?? Guid.Empty,
                          targetBlock.IsStandaloneGroup)))))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            if (IsFieldDragActive &&
                (targetContext is not DynamicRecordFieldItem targetField ||
                 (!_dragCoordinator.IsActive && !targetField.IsDropTargetEnabled) ||
                 !_dragCoordinator.CanTargetField(targetField.Id, targetField.Definition.BlockDefinitionId)))
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            e.AcceptedOperation = DataPackageOperation.Copy;
            BeginReorderDrag();
            SetDropTargetVisual(sender, true, ResolveDropInsertAfter(sender, e));
        }
        catch (Exception exception)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            LogDragException("Target.DragOver", exception, sender);
        }
    }

    private void OnDropTargetDragLeave(object? sender, DragEventArgs e)
    {
        StopDragAutoScroll(ClientEditScrollView);
        try
        {
            LogDragOverTarget("Target.DragLeave", sender);
            SetDropTargetVisual(sender, false, false);
        }
        catch (Exception exception)
        {
            LogDragException("Target.DragLeave", exception, sender);
        }
    }

    private void OnTailDropTargetDragOver(object? sender, DragEventArgs e)
    {
        UpdateDragAutoScroll(e, ClientEditScrollView, horizontal: false);
        try
        {
            if (!_viewModel.IsStructureEditing)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            var target = GetDropTargetElement(sender);
            var isPageEnd = target is Border { AutomationId: "PageEndInsertion" } && IsBlockDragActive;
            var targetContext = GetDropTargetBindingContext(sender);
            var isBlockEnd = IsFieldDragActive &&
                targetContext is DynamicRecordBlockItem targetBlock &&
                targetBlock.IsFieldEndDropTarget &&
                _dragCoordinator.CanTargetBlockEnd(targetBlock.BlockDefinitionId);

            if (isPageEnd)
            {
                var siblings = _viewModel.EditableDynamicBlocks
                    .Where(block => !block.IsStandaloneGroup).ToList();
                var sourceIndex = siblings.FindIndex(block =>
                    block.BlockDefinitionId == _dragCoordinator.SourceId);
                if (sourceIndex >= 0 && sourceIndex == siblings.Count - 1)
                {
                    e.AcceptedOperation = DataPackageOperation.None;
                    ResetTailDropZoneVisual();
                    return;
                }
            }

            if (isBlockEnd && targetContext is DynamicRecordBlockItem endBlock)
            {
                var sourceIndex = endBlock.Fields.ToList().FindIndex(field =>
                    field.Id == _dragCoordinator.SourceId);
                if (endBlock.BlockDefinitionId == _dragCoordinator.ParentBlockId &&
                    sourceIndex >= 0 && sourceIndex == endBlock.Fields.Count - 1)
                {
                    e.AcceptedOperation = DataPackageOperation.None;
                    ResetTailDropZoneVisual();
                    return;
                }
            }

            if (!isPageEnd && !isBlockEnd)
            {
                e.AcceptedOperation = DataPackageOperation.None;
                return;
            }

            LogDragOverTarget("Tail.DragOver", sender);
            e.AcceptedOperation = DataPackageOperation.Copy;
            SetTailDropZoneVisual(sender, true);
        }
        catch (Exception exception)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            LogDragException("Tail.DragOver", exception, sender);
        }
    }

    private void OnTailDropTargetDragLeave(object? sender, DragEventArgs e)
    {
        StopDragAutoScroll(ClientEditScrollView);
        try
        {
            LogDragOverTarget("Tail.DragLeave", sender);
            SetTailDropZoneVisual(sender, false);
        }
        catch (Exception exception)
        {
            LogDragException("Tail.DragLeave", exception, sender);
        }
    }

    private void SetTailDropZoneVisual(object? sender, bool isTarget)
    {
        if (GetDropTargetElement(sender) is not Border target)
            return;

        if (!isTarget)
        {
            if (ReferenceEquals(_activeTailDropZone, target))
                ResetTailDropZoneVisual();
            return;
        }

        if (ReferenceEquals(_activeTailDropZone, target))
            return;

        ResetTailDropZoneVisual();
        _activeTailDropZone = target;
        if (GetTailInsertionIndicator(target) is Border indicator)
        {
            indicator.BackgroundColor = GetThemeColor("Accent", "#176B57");
            indicator.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
            indicator.StrokeThickness = 2;
            indicator.Opacity = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "✓";
                label.TextColor = GetThemeColor("OnAccent", "#FFFFFF");
            }
        }
    }

    private void ResetTailDropZoneVisual()
    {
        if (_activeTailDropZone is null)
            return;

        var target = _activeTailDropZone;
        _activeTailDropZone = null;
        if (GetTailInsertionIndicator(target) is Border indicator)
        {
            indicator.BackgroundColor = GetThemeColor("DragTargetBackground", "#E4F1EC");
            indicator.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            indicator.ScaleY = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "↓";
                label.TextColor = GetThemeColor("DragTargetBorder", "#176B57");
            }
        }
    }

    private static Border? GetTailInsertionIndicator(Border target) =>
        target.Content switch
        {
            Border indicator when indicator.AutomationId == "TailInsertionIndicator" => indicator,
            Grid grid => grid.Children.OfType<Border>().FirstOrDefault(child => child.AutomationId == "TailInsertionIndicator"),
            _ => null
        };

    private void AnimateTailPlaceholder(Border target, double targetHeight)
    {
        const string animationName = "TailInsertionPlaceholder";
        target.AbortAnimation(animationName);
        var animation = new Animation(value => target.HeightRequest = value, Math.Max(0, target.HeightRequest), targetHeight);
        animation.Commit(target, animationName, rate: 16, length: 130, easing: Easing.CubicOut);
    }

    private void SetDropTargetVisual(object? sender, bool isTarget, bool insertAfter)
    {
        if (GetDropTargetElement(sender) is not View target)
            return;

        if (!isTarget)
        {
            if (ReferenceEquals(_activeDropTarget, target))
                ResetDropTargetVisual();
            return;
        }

        if (ReferenceEquals(_activeDropTarget, target) && _activeDropInsertAfter == insertAfter)
            return;

        ResetDropTargetVisual();
        _activeDropTarget = target;
        _activeDropInsertAfter = insertAfter;

        // DragOver can fire many times per second. Only update paint properties:
        // no margins, animations, scaling or layout re-measure during a native drag.
        target.Opacity = 1;
        if (target is Border border)
        {
            border.StrokeThickness = 2.5;
            border.Stroke = new SolidColorBrush(GetThemeColor("DragTargetBorder", "#176B57"));
            border.BackgroundColor = GetThemeColor("DragSourceBackground", "#E4F1EC");
        }
        else
        {
            target.BackgroundColor = GetThemeColor("DragSourceBackground", "#E4F1EC");
        }
    }

    private void ResetDropTargetVisual()
    {
        if (_activeDropTarget is Border border)
        {
            border.StrokeThickness = 1;
            border.Stroke = new SolidColorBrush(GetThemeColor("DragInactiveBorder", "#E1E8E4"));
            border.BackgroundColor = Colors.Transparent;
        }
        else if (_activeDropTarget is not null)
        {
            _activeDropTarget.BackgroundColor = Colors.Transparent;
        }

        if (_activeDropTarget is not null)
            _activeDropTarget.Opacity = 1;

        _activeDropTarget = null;
        _activeDropInsertAfter = false;
    }

    // Drop targets cover the object for reliable Android hit-testing, but a
    // drop is accepted only in its top/bottom insertion bands. The middle of
    // an object is deliberately not a valid destination.
    private bool TryResolveInsertionEdge(object? sender, DragEventArgs e, out bool insertAfter)
    {
        insertAfter = false;
        if (GetDropTargetElement(sender) is not VisualElement target || target.Height <= 0)
            return false;

        if (target.AutomationId == "InsertionBefore")
            return true;

        var position = e.GetPosition(target);
        if (!position.HasValue)
            return false;

        insertAfter = position.Value.Y >= target.Height / 2d;
        return true;
    }

    private bool TryResolveInsertionEdge(object? sender, DropEventArgs e, out bool insertAfter)
    {
        insertAfter = false;
        if (GetDropTargetElement(sender) is not VisualElement target || target.Height <= 0)
            return false;

        // Spatial reordering: the upper half means "before", the lower half
        // means "after". The whole card is a forgiving hit target; users do not
        // need to aim at a thin insertion strip.
        if (target.AutomationId == "InsertionBefore")
            return true;

        var position = e.GetPosition(target);
        if (!position.HasValue)
            return false;

        insertAfter = position.Value.Y >= target.Height / 2d;
        return true;
    }

    private bool ResolveDropInsertAfter(object? sender, DragEventArgs e)
    {
        if (GetDropTargetElement(sender) is not VisualElement target)
            return false;

        var position = e.GetPosition(target);
        if (!position.HasValue || target.Height <= 0)
            return false;

        return position.Value.Y >= target.Height / 2d;
    }

    private bool ResolveDropInsertAfter(object? sender, DropEventArgs e)
    {
        if (GetDropTargetElement(sender) is not VisualElement target)
            return false;

        var position = e.GetPosition(target);
        if (!position.HasValue || target.Height <= 0)
            return false;

        return position.Value.Y >= target.Height / 2d;
    }

    // MAUI raises gesture events from the GestureRecognizer, not reliably
    // from the visual element that owns it. Resolve the attached view before
    // measuring pointer position or applying drop-target feedback.
    private static VisualElement? GetDropTargetElement(object? sender) =>
        sender switch
        {
            VisualElement visual => visual,
            GestureRecognizer recognizer when recognizer.Parent is VisualElement parent => parent,
            _ => null
        };

    private static Border? GetPageTabBorder(object? sender) =>
        GetDropTargetElement(sender) switch
        {
            Border border => border,
            Button button when button.Parent is Border border => border,
            _ => null
        };

    private static object? GetDropTargetBindingContext(object? sender) =>
        sender switch
        {
            GestureRecognizer { Parent: BindableObject parent } => parent.BindingContext,
            BindableObject bindable => bindable.BindingContext,
            _ => null
        };

    private DynamicRecordBlockItem? _activeBlockInsertionTarget;
    private DynamicRecordFieldItem? _activeFieldInsertionTarget;
    private readonly List<DynamicRecordBlockItem> _trackedReorderBlocks = [];
    private readonly List<DynamicRecordFieldItem> _trackedReorderFields = [];
    private readonly List<DynamicRecordFieldItem> _trackedFieldDropScopeItems = [];
    private readonly List<DynamicRecordBlockItem> _trackedFieldEndBlocks = [];

    private void SetBlockReorderTarget(DynamicRecordBlockItem block, bool value)
    {
        if (block.IsDropTargetEnabled == value) return;
        block.IsDropTargetEnabled = value;
        block.IsReorderTarget = false;
        if (value) _trackedReorderBlocks.Add(block);
        else _trackedReorderBlocks.Remove(block);
    }

    private void SetFieldReorderTarget(DynamicRecordFieldItem field, bool value)
    {
        if (field.IsDropTargetEnabled == value) return;
        field.IsDropTargetEnabled = value;
        field.IsReorderTarget = false;
        if (value) _trackedReorderFields.Add(field);
        else _trackedReorderFields.Remove(field);
    }

    private void SetBlockFieldEndDropTarget(DynamicRecordBlockItem block, bool value)
    {
        if (block.IsSystemRequired && value) return;
        if (block.IsFieldEndDropTarget == value) return;
        block.IsFieldEndDropTarget = value;
        if (value) _trackedFieldEndBlocks.Add(block);
        else _trackedFieldEndBlocks.Remove(block);
    }
    private void SetFieldDropScope(DynamicRecordBlockItem block, bool value)
    {
        if (block.IsSystemRequired && value) return;
        foreach (var field in block.Fields)
        {
            if (field.IsDropScopeActive == value) continue;
            field.IsDropScopeActive = value;
            if (value) _trackedFieldDropScopeItems.Add(field);
            else _trackedFieldDropScopeItems.Remove(field);
        }
    }

    private void RefreshNoOpInsertionSlots()
    {
        var blocks = _viewModel.EditableDynamicBlocks;
        foreach (var block in blocks)
        {
            block.IsNoOpInsertionTarget = false;
            foreach (var field in block.Fields)
                field.IsNoOpInsertionTarget = false;
        }

        if (!_dragCoordinator.IsActive)
            return;

        if (_dragCoordinator.IsBlockDrag)
        {
            var siblings = blocks.Where(block => !block.IsStandaloneGroup).ToList();
            var sourceIndex = siblings.FindIndex(block =>
                block.BlockDefinitionId == _dragCoordinator.SourceId);
            if (sourceIndex < 0)
                return;

            // Keep the two adjacent slots visible but disabled: before the
            // source and before its next sibling both preserve the current order.
            foreach (var targetIndex in StructureEditorEngine.GetNoOpInsertionTargetIndices(sourceIndex, siblings.Count))
                siblings[targetIndex].IsNoOpInsertionTarget = true;
            return;
        }

        if (!_dragCoordinator.IsFieldDrag)
            return;

        if (_dragCoordinator.ParentBlockId == Guid.Empty)
        {
            var standaloneFields = blocks.Where(block => block.IsStandaloneGroup)
                .SelectMany(block => block.Fields).ToList();
            MarkNoOpFieldSlots(standaloneFields, _dragCoordinator.SourceId);
            return;
        }

        var sourceBlock = blocks.FirstOrDefault(block =>
            block.BlockDefinitionId == _dragCoordinator.ParentBlockId);
        if (sourceBlock is null)
            return;

        MarkNoOpFieldSlots(sourceBlock.Fields.ToList(), _dragCoordinator.SourceId);
        var sourceField = sourceBlock.Fields.FirstOrDefault(field => field.Id == _dragCoordinator.SourceId);
        if (sourceField is not null &&
            sourceBlock.Fields.IndexOf(sourceField) == sourceBlock.Fields.Count - 1)
            sourceBlock.IsNoOpInsertionTarget = true;
    }

    private static void MarkNoOpFieldSlots(
        IReadOnlyList<DynamicRecordFieldItem> siblings,
        Guid sourceId)
    {
        var sourceIndex = -1;
        for (var index = 0; index < siblings.Count; index++)
        {
            if (siblings[index].Id == sourceId)
            {
                sourceIndex = index;
                break;
            }
        }

        if (sourceIndex < 0)
            return;

        foreach (var targetIndex in StructureEditorEngine.GetNoOpInsertionTargetIndices(sourceIndex, siblings.Count))
            siblings[targetIndex].IsNoOpInsertionTarget = true;
    }

    private void ClearTrackedReorderTargets()
    {
        foreach (var block in _trackedReorderBlocks)
        {
            block.IsDropTargetEnabled = false;
            block.IsReorderTarget = false;
            block.IsNoOpInsertionTarget = false;
        }

        // DragLeave is not guaranteed to run before DropCompleted. Clear the
        // currently highlighted data item explicitly so no target stays lit
        // after a successful drop or cancellation.
        if (_activeBlockInsertionTarget is not null)
            _activeBlockInsertionTarget.IsReorderTarget = false;
        if (_activeFieldInsertionTarget is not null)
            _activeFieldInsertionTarget.IsReorderTarget = false;
        _activeBlockInsertionTarget = null;
        _activeFieldInsertionTarget = null;

        foreach (var field in _trackedReorderFields)
        {
            field.IsDropTargetEnabled = false;
            field.IsReorderTarget = false;
            field.IsNoOpInsertionTarget = false;
        }
        foreach (var field in _trackedFieldDropScopeItems)
            field.IsDropScopeActive = false;
        foreach (var block in _trackedFieldEndBlocks)
            block.IsFieldEndDropTarget = false;

        // These model flags are authoritative even if a view was recycled and
        // therefore never entered one of the legacy tracking lists.
        foreach (var block in _viewModel.EditableDynamicBlocks)
        {
            block.IsNoOpInsertionTarget = false;
            block.IsFieldEndDropTarget = false;
            foreach (var field in block.Fields)
                field.IsNoOpInsertionTarget = false;
        }

        _trackedReorderBlocks.Clear();
        _trackedReorderFields.Clear();
        _trackedFieldDropScopeItems.Clear();
        _trackedFieldEndBlocks.Clear();
    }

    // Keep Android's native drag-shadow implementation. Rendering an entire nested
    // MAUI card through a custom View.DragShadowBuilder on the UI thread can stall
    // the Android drag-start handshake and trigger an Application Not Responding dialog.
    // The native default shadow is intentionally preferred until a lightweight,
    // independently rendered preview can be supplied.
    
    private void BeginReorderDrag(string? dragKind = null, Guid sourceId = default, Guid parentBlockId = default)
    {
        LogDrag("Session.Begin.Request", detail: $"RequestedKind={dragKind}; RequestedSource={sourceId}; RequestedParent={parentBlockId}");
        if (dragKind is not null)
        {
            var kind = string.Equals(dragKind, "block", StringComparison.Ordinal)
                ? StructureEditorEngine.DragKind.Block
                : StructureEditorEngine.DragKind.Field;
            _dragCoordinator.Begin(kind, sourceId, parentBlockId);
            IsBlockDragActive = kind == StructureEditorEngine.DragKind.Block;
            IsFieldDragActive = kind == StructureEditorEngine.DragKind.Field;
        }

        IsReorderDragActive = _dragCoordinator.IsActive;
        LogDrag("Session.Begin.Completed");
    }

    private void EndReorderDrag()
    {
        if (_dropHandlerDepth > 0)
        {
            LogDrag("Session.End.Deferred", detail: $"ActiveDropHandlers={_dropHandlerDepth}");
            return;
        }

        EndReorderDragCore();
    }

    private void EndReorderDragCore()
    {
        StopDragAutoScroll();
        LogDrag("Session.End.Start");
        // Always release the logical session even if Android has already detached
        // a native view while cancelling a drag. Cleanup must never leave the
        // editor stuck in reorder mode or throw from DropCompleted (async-void).
        try
        {
            // Only the source items can carry drag-source visuals. Reset those
            // references directly instead of walking every block and field on
            // every drop/cancel, which would add an O(n) UI-thread pass.
            if (_draggedSourceField is not null)
                _draggedSourceField.IsDragSource = false;
            if (_draggedSourceBlock is not null)
                _draggedSourceBlock.IsDragSource = false;
            _draggedSourceField = null;
            _draggedSourceBlock = null;
            if (_draggedFieldScopeBlock is not null)
                _draggedFieldScopeBlock.IsFieldDropScopeActive = false;
            _draggedFieldScopeBlock = null;

            ResetPageDropTargetVisual();
            ResetDropTargetVisual();
            ResetInsertionZoneVisual();
            ResetTailDropZoneVisual();
            ClearTrackedReorderTargets();

            // MAUI/Android does not guarantee DragLeave or DropCompleted ordering.
            // A block-tail target is a transient visual affordance and must never
            // survive the drag session, even if its tracking collection was
            // cleared/rebuilt while the gesture was active.
            foreach (var block in _viewModel.EditableDynamicBlocks)
                block.IsFieldEndDropTarget = false;
        }
        finally
        {
            _dragCoordinator.End();
            IsReorderDragActive = false;
            IsBlockDragActive = false;
            IsFieldDragActive = false;
            _draggedFieldParentBlockId = Guid.Empty;
            _lastLoggedDragOverTarget = null;
            LogDrag("Session.End.Completed");
        }
    }

    private static Color GetThemeColor(string key, string fallback)
    {
        var resources = Microsoft.Maui.Controls.Application.Current?.Resources;
        if (resources is not null && resources.TryGetValue(key, out var value) && value is Color color)
            return color;

        return Color.FromArgb(fallback);
    }

    private async void OnCallDynamicFieldClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
            await _viewModel.CallDynamicFieldAsync(field);
    }

    private async void OnOpenDynamicFieldClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
            await _viewModel.OpenExternalFieldAsync(field);
    }

    private async void OnPickLocationClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
        {
            // Set the guard before MAUI starts modal navigation; OnDisappearing
            // can run before ModalStack reflects the new picker page.
            _isOpeningLocationPicker = true;
            try
            {
                await _viewModel.PickDynamicLocationAsync(field);
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Localisation impossible", exception.Message, "OK");
            }
            finally
            {
                _isOpeningLocationPicker = false;
            }
        }
    }

    private async void OnOpenMapClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
        {
            await _viewModel.OpenDynamicMapAsync(field);
        }
    }

    private async void OnOpenDocumentClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field } ||
            string.IsNullOrWhiteSpace(field.DocumentPath)) return;
        var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
        if (!UltimateManager.Services.DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, field.DocumentPath) ||
            !File.Exists(field.DocumentPath))
        {
            await DisplayAlertAsync("Document indisponible", "Le chemin du document n’est pas valide ou le fichier est absent.", "OK");
            return;
        }

        try
        {
            await Launcher.Default.OpenAsync(new OpenFileRequest("Ouvrir le document", new ReadOnlyFile(field.DocumentPath)));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

    private async void OnPickDocumentClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field })
        {
            return;
        }

        var file = await FilePicker.Default.PickAsync(new PickOptions { PickerTitle = "Sélectionner un document" });
        if (file is null)
        {
            return;
        }

        try
        {
            var documentsDirectory = System.IO.Path.Combine(FileSystem.AppDataDirectory, "documents");
            Directory.CreateDirectory(documentsDirectory);
            var destination = UltimateManager.Services.DocumentStoragePath.CreateDestinationPath(documentsDirectory, file.FileName);
            await using var source = await file.OpenReadAsync();
            await UltimateManager.Services.DocumentStoragePath.CopyToFileAsync(source, destination);
            field.DocumentPath = destination;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Import impossible", exception.Message, "OK");
        }
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) =>
        await OpenMeetingEditorAsync(null);

    private async void OnOpenAgendaHistoryClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsNewClient)
        {
            await DisplayAlertAsync("Contact non enregistré",
                "Enregistrez d’abord le contact pour consulter son historique détaillé.", "OK");
            return;
        }

        await Shell.Current.GoToAsync($"{nameof(AgendaHistoryPage)}?contactId={_viewModel.ClientId}");
    }

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: UltimateManager.Models.Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId)
    {
        if (_viewModel.IsNewClient)
        {
            await DisplayAlertAsync("Contact non enregistré", "Enregistrez d’abord le contact avant de lui ajouter un rendez-vous.", "OK");
            return;
        }

        try
        {
            var page = await _meetingEditorPageFactory.CreateAsync(
                meetingId,
                contactId: _viewModel.ClientId,
                initialDate: null,
                onChanged: () => _viewModel.RefreshMeetingsAsync());
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Rendez-vous indisponible", exception.Message, "OK");
        }
    }

    private async void OnRetryAutoSaveClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.FlushAutoSaveAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK");
        }
    }

    private void OnUndoStructureClicked(object? sender, EventArgs e)
    {
        if (_viewModel.UndoStructure())
            EndReorderDrag();
    }

    private void OnRedoStructureClicked(object? sender, EventArgs e)
    {
        if (_viewModel.RedoStructure())
            EndReorderDrag();
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var isNewClient = !_viewModel.IsEditing;
        try
        {
            if (!_viewModel.ValidateForSave())
            {
                await DisplayAlertAsync("Vérifier les champs", "Vérifiez l’identité et les coordonnées avant d’enregistrer.", "OK");
                return;
            }

            if (isNewClient)
            {
                if (!await _viewModel.SaveAsync())
                {
                    await DisplayAlertAsync("Enregistrement impossible", "La fiche client n’a pas pu être enregistrée.", "OK");
                    return;
                }
            }

            else
            {
                await _viewModel.SaveStructureAsync();
                if (!_viewModel.IsExternalRecord && !await _viewModel.SaveDynamicAsync())
                {
                    await DisplayAlertAsync("Enregistrement impossible", "Les valeurs de la fiche n’ont pas pu être enregistrées.", "OK");
                    return;
                }

                if (!await _viewModel.SaveAsync())
                {
                    await DisplayAlertAsync("Vérifier les champs", "Vérifiez l’identité et les coordonnées avant d’enregistrer.", "OK");
                    return;
                }
            }

            await _automaticBackupService.SaveAfterChangeAsync();

            if (_viewModel.IsExternalRecord)
                await Navigation.PopAsync();
            else
                await Shell.Current.GoToAsync(isNewClient ? $"../ClientDetailsPage?id={_viewModel.ClientId}" : "..");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e)
    {
        if (_viewModel.IsExistingStructureEditing)
        {
            if (!await DisplayAlertAsync(
                    "Abandonner les changements de structure",
                    "Les modifications de structure non validées seront abandonnées. Les données déjà enregistrées du contact seront conservées.",
                    "Abandonner",
                    "Continuer l’édition"))
                return;

            try
            {
                await _viewModel.CancelStructureEditingAsync();
                if (_viewModel.IsExternalRecord)
                    await Navigation.PopAsync();
                else
                    await Shell.Current.GoToAsync("..");
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Annulation impossible", exception.Message, "OK");
            }
            return;
        }

        if (_viewModel.IsNewClient && !await DisplayAlertAsync(
                "Abandonner la fiche",
                "Cette nouvelle fiche n’a pas encore été créée. Les informations saisies seront perdues. Continuer ?",
                "Abandonner",
                "Rester"))
        {
            return;
        }

        // Existing contact and appointment records use Cancel as a value rollback,
        // not as navigation. Structure-edit cancellation is handled above.
        if (!_viewModel.IsNewClient)
        {
            _viewModel.CancelValueEditing();
            return;
        }

        _viewModel.CancelDraft();
        await Shell.Current.GoToAsync("..");
    }

}
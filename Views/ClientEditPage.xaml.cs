using Microsoft.Maui.Graphics;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class ClientEditPage : ContentPage, IQueryAttributable
{
    private readonly ClientEditViewModel _viewModel;
    private readonly DragCoordinator _dragCoordinator = new();
    private readonly UltimateManager.Services.IClientService _clientService;
    private readonly UltimateManager.Services.IAutomaticBackupService _automaticBackupService;
    private readonly MeetingEditorPageFactory _meetingEditorPageFactory;
    private readonly TemplateClientSelectionPageFactory _selectionPageFactory;
    private bool _hasClientQuery;
    private DynamicRecordBlockItem? _insertTargetBlock;
    private View? _activeDropTarget;
        private bool _activeDropInsertAfter;
    private Border? _activeTailDropZone;
    private Grid? _activeInsertionZone;
    private DynamicRecordBlockItem? _draggedSourceBlock;
    private DynamicRecordFieldItem? _draggedSourceField;
    private DynamicRecordBlockItem? _draggedFieldScopeBlock;
    private bool _isReorderDragActive;
    private bool _isBlockDragActive;
    private bool _isFieldDragActive;
    private Guid _draggedFieldParentBlockId;
    private IDispatcherTimer? _dragAutoScrollTimer;
    private double? _lastDragPointerY;
    private DateTime _dragEdgeEnteredAt;
    private bool _isDragScrollTickRunning;
    private Thickness? _activeDropTargetOriginalMargin;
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

    private async void OnBlockFieldsEndDrop(object? sender, DropEventArgs e)
    {
        ResetDropTargetVisual();
        ResetInsertionZoneVisual();
        ResetTailDropZoneVisual();
        var dragText = await GetDragTextSafelyAsync(e);
        if (!_viewModel.IsStructureEditing)
        {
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
            if (TryGetPaletteItem(e, out var paletteKind, out var paletteType, out _) && paletteKind == "field")
            {
                e.Handled = true;
                var paletteItem = _viewModel.FieldPaletteItems.First(item => item.Type == paletteType);
                var label = await DisplayPromptAsync("Nouveau champ dans le bloc", "Nom du champ", "Ajouter", "Annuler", paletteItem.Label);
                if (label is not null)
                    await _viewModel.AddFieldAsync(targetBlock, paletteType, label.Trim());

                return;
            }

            if (!TryGetGuid(e, dragText, "client-field-id", out var sourceId) ||
                !TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockId))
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
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
        finally
        {
            EndReorderDrag();
        }
    }

    private async void OnPageEndDrop(object? sender, DropEventArgs e)
    {
        ResetDropTargetVisual();
        ResetTailDropZoneVisual();
        var dragText = await GetDragTextSafelyAsync(e);
        if (!_viewModel.IsStructureEditing)
        {
            EndReorderDrag();
            return;
        }

        try
        {
            if (TryGetGuid(e, dragText, "client-block-id", out var sourceBlockId))
            {
                e.Handled = true;
                await _viewModel.MovePageItemToEndAsync("Block", sourceBlockId);
                return;
            }

            if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                TryGetGuid(e, dragText, "client-field-block-id", out var sourceParentBlockId) &&
                sourceParentBlockId == Guid.Empty)
            {
                e.Handled = true;
                await _viewModel.MovePageItemToEndAsync("Field", sourceFieldId);
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
        finally
        {
            EndReorderDrag();
        }
    }

    public ClientEditPage(
        ClientEditViewModel viewModel,
        UltimateManager.Services.IClientService clientService,
        UltimateManager.Services.IAutomaticBackupService automaticBackupService,
        MeetingEditorPageFactory meetingEditorPageFactory,
        TemplateClientSelectionPageFactory selectionPageFactory)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _clientService = clientService ?? throw new ArgumentNullException(nameof(clientService));
        _automaticBackupService = automaticBackupService ?? throw new ArgumentNullException(nameof(automaticBackupService));
        _meetingEditorPageFactory = meetingEditorPageFactory ?? throw new ArgumentNullException(nameof(meetingEditorPageFactory));
        _selectionPageFactory = selectionPageFactory ?? throw new ArgumentNullException(nameof(selectionPageFactory));
        BindingContext = _viewModel;
        _viewModel.Load(null);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasClientQuery && !_viewModel.IsTemplateSelectionLoaded)
        {
            await _viewModel.LoadTemplateSelectionAsync(Guid.Empty);
        }
    }

    public async void ApplyQueryAttributes(IDictionary<string, object> query)
    {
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

            var client = await _clientService.GetByIdAsync(id);
            _viewModel.Load(client, structureEditing);
            await _viewModel.LoadTemplateSelectionAsync(id);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Chargement impossible", exception.Message, "OK");
        }
    }

    protected override async void OnDisappearing()
    {
        try { await _viewModel.FlushAutoSaveAsync(); }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modifications non sauvegardées", exception.Message, "OK");
        }
        EndReorderDrag();
        base.OnDisappearing();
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
        if (sender is Button { BindingContext: DynamicFormTemplatePage page })
        {
            await _viewModel.FlushAutoSaveAsync();
            _viewModel.SelectPage(page.Id);
        }
    }

    private async void OnBlockLockClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block }) return;
        try
        {
            await _viewModel.ToggleBlockLockAsync(block);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnAddPageClicked(object? sender, EventArgs e)
    {
        var title = await DisplayPromptAsync("Nouvelle page", "Nom de la page", "Ajouter", "Annuler");
        if (title is null) return;
        try { await _viewModel.AddPageAsync(title); }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
    }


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
                var choices = new[] { "Champ indépendant" }.Concat(targets.Select(item => item.Name)).ToArray();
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
                    var target = targets.FirstOrDefault(item => item.Name == destination);
                    if (target is null) return;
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
        if (GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem block)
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

    private async void OnBlockOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block })
            return;

        if (block.IsStandaloneGroup)
            return;
        var actions = new[] { "Déplacer vers…", "Copier", "Enregistrer comme modèle", "Supprimer le bloc" };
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
            var others = _viewModel.EditableDynamicBlocks
                .Where(item => !item.IsStandaloneGroup && item.BlockDefinitionId != block.BlockDefinitionId)
                .ToList();
            if (others.Count == 0) return;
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
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field })
            return;

        var sourceBlock = _viewModel.FindBlock(field);
        if (sourceBlock is null || sourceBlock.IsStandaloneGroup)
        {
            var standaloneChoice = await DisplayActionSheetAsync(
                $"Champ autonome « {field.Label} »",
                "Annuler",
                null,
                "Déplacer vers…",
                "Copier",
                "Supprimer le champ");
            if (standaloneChoice == "Copier")
                ActivateFieldClipboard(field);
            else if (standaloneChoice == "Déplacer vers…")
                await MovePageItemAsync("Field", field.Id, field.Label);
            else if (standaloneChoice == "Supprimer le champ")
                OnDeleteFieldClicked(sender, e);
            return;
        }

        var selected = await DisplayActionSheetAsync(
            $"Champ « {field.Label} »",
            "Annuler",
            null,
            "Déplacer vers…",
            "Copier",
            "Supprimer le champ");

        if (selected == "Copier")
            ActivateFieldClipboard(field);
        else if (selected == "Déplacer vers…")
        {
            var others = sourceBlock.Fields.Where(item => item.Id != field.Id).ToList();
            var choices = others.Select((item, index) => $"{index + 1}. Avant : {item.Label}").Append("À la fin du bloc").ToArray();
            var position = await DisplayActionSheetAsync("Nouvelle position", "Annuler", null, choices);
            if (string.IsNullOrWhiteSpace(position) || position == "Annuler") return;
            var currentIndex = sourceBlock.Fields.IndexOf(field);
            var targetIndex = position == "À la fin du bloc"
                ? sourceBlock.Fields.Count - 1
                : Array.IndexOf(choices, position);
            if (targetIndex < 0) return;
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
        if (!_viewModel.IsStructureEditing) { e.Cancel = true; return; }
        e.Data.Text = "UltimateManager|palette|block";
        e.Data.Properties["palette-item-kind"] = "block";
    }

    private void OnPaletteFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (!_viewModel.IsStructureEditing ||
            GetDropTargetBindingContext(sender) is not FieldPaletteItem item)
        {
            e.Cancel = true;
            return;
        }

        e.Data.Text = $"UltimateManager|palette|field|{item.Type}|{Uri.EscapeDataString(item.Label)}";
        e.Data.Properties["palette-item-kind"] = "field";
        e.Data.Properties["palette-field-type"] = item.Type.ToString();
        e.Data.Properties["palette-field-label"] = item.Label;
    }

    private void OnPageDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (!_viewModel.IsStructureEditing) { e.Cancel = true; return; }
        if (GetDropTargetBindingContext(sender) is DynamicFormTemplatePage page)
        {
            e.Data.Text = $"UltimateManager|page|{page.Id}";
            e.Data.Properties["client-page-id"] = page.Id.ToString();
        }
        else
        {
            e.Cancel = true;
        }
    }

    private async void OnPageDrop(object? sender, DropEventArgs e)
    {
        ResetDropTargetVisual();
        ResetTailDropZoneVisual();
        var dragText = await GetDragTextSafelyAsync(e);
        if (!_viewModel.IsStructureEditing ||
            GetDropTargetBindingContext(sender) is not DynamicFormTemplatePage target)
            return;

        try
        {
            if (TryGetPaletteItem(e, out var paletteKind, out var paletteType, out _))
            {                e.Handled = true;
                _viewModel.SelectPage(target.Id);
                if (paletteKind == "block")
                {
                    var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Ajouter", "Annuler", "Nouveau bloc");
                    if (!string.IsNullOrWhiteSpace(name))
                        await _viewModel.AddBlockAsync(name.Trim());
                }
                else
                {
                    await DisplayAlertAsync(
                        "Choisir un bloc",
                        "Pour ajouter un champ, déposez-le directement sur le bloc qui doit le contenir.",
                        "OK");
                }
                return;
            }

            if (TryGetGuid(e, dragText, "client-page-id", out var sourcePageId))
            {
                e.Handled = true;
                if (sourcePageId != target.Id)
                    await _viewModel.MovePageToTargetAsync(sourcePageId, target.Id);
                return;
            }

            if (TryGetGuid(e, dragText, "client-block-id", out var sourceBlockId))
            {
                e.Handled = true;
                await _viewModel.MovePageItemToPageAsync("Block", sourceBlockId, target.Id);
                return;
            }

            if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockForField) &&
                sourceBlockForField == Guid.Empty)
            {
                e.Handled = true;
                await _viewModel.MovePageItemToPageAsync("Field", sourceFieldId, target.Id);
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
    }

    private void ShowAddElementSheet(DynamicRecordBlockItem? targetBlock)
    {
        if (!_viewModel.IsStructureEditing || IsReorderDragActive || _isAddingStructureItem)
            return;

        _insertTargetBlock = targetBlock;
        StandaloneFieldSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        AddElementSheet.IsVisible = true;
    }

    private void OnInsertAfterBlockClicked(object? sender, EventArgs e)
    {
        var block = (sender as BindableObject)?.BindingContext as DynamicRecordBlockItem;
        if (block is null)
            return;
        ShowAddElementSheet(block);
    }

    private void OnInsertAtPageEndClicked(object? sender, EventArgs e) =>
        ShowAddElementSheet(null);

    private void OnCloseAddSheetClicked(object? sender, EventArgs e)
    {
        AddElementSheet.IsVisible = false;
        _insertTargetBlock = null;
    }

    private void OnAddStandaloneFieldFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
        AddElementSheet.IsVisible = false;
        ListObjectSheet.IsVisible = false;
        StandaloneFieldSheet.IsVisible = true;
    }

    private void OnAddListFromSheetClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem) return;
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
    }

    private bool _isAddingStructureItem;

    private async void OnStandaloneFieldSelectedClicked(object? sender, EventArgs e)
    {
        if (_isAddingStructureItem || sender is not Button { BindingContext: FieldPaletteItem paletteItem })
            return;

        _isAddingStructureItem = true;
        try
        {
            var label = await DisplayPromptAsync(
                "Nouveau champ",
                "Nom affiché sur la fiche",
                "Ajouter",
                "Annuler",
                initialValue: paletteItem.Label);

            if (string.IsNullOrWhiteSpace(label))
                return;

            if (_insertTargetBlock is { IsStandaloneGroup: false } targetBlock)
            {
                await _viewModel.AddFieldAsync(targetBlock, paletteItem.Type, label.Trim());
            }
            else
            {
                string? anchorType = null;
                Guid? anchorId = null;
                if (_insertTargetBlock is { IsStandaloneGroup: true } standaloneItem &&
                    standaloneItem.Fields.FirstOrDefault() is { } standaloneField)
                {
                    anchorType = "Field";
                    anchorId = standaloneField.Id;
                }

                await _viewModel.AddStandaloneFieldAfterAsync(
                    paletteItem.Type, label.Trim(), anchorType, anchorId);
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
            OnCloseObjectPickerSheetsClicked(this, EventArgs.Empty);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnAddBlockFromSheetClicked(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Nouveau bloc", "Nom du bloc", "Créer", "Annuler", initialValue: "Nouveau bloc");
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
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
            OnCloseAddSheetClicked(this, EventArgs.Empty);
        }
        catch (Exception exception) { await DisplayAlertAsync("Ajout impossible", exception.Message, "OK"); }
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
        var selectedPageTitle = await DisplayActionSheetAsync("Déplacer vers quelle page ?", "Annuler", null, pageChoices.Select(page => page.Title).ToArray());
        var targetPage = pageChoices.FirstOrDefault(page => page.Title == selectedPageTitle);
        if (targetPage is null) return;
        if (targetPage.Id != sourcePage.Id)
            await _viewModel.MovePageItemToPageAsync(itemType, itemId, targetPage.Id);
        _viewModel.SelectPage(targetPage.Id);
        var targetItems = targetPage.Items.OrderBy(item => item.DisplayOrder).Where(item =>
            !(string.Equals(item.Type, itemType, StringComparison.OrdinalIgnoreCase) &&
              (itemType == "Block" ? item.BlockId == itemId : item.FieldId == itemId))).ToList();
        var labels = targetItems.Select(item =>
        {
            if (item.Type == "Block") return _viewModel.EditableDynamicBlocks.FirstOrDefault(block => block.BlockDefinitionId == item.BlockId)?.Name ?? "Bloc";
            return _viewModel.EditableDynamicBlocks.SelectMany(block => block.Fields).FirstOrDefault(field => field.Id == item.FieldId)?.Label ?? "Champ";
        }).ToList();
        var choices = labels.Select((title, index) => $"Avant : {title} ({index + 1})").Append("À la fin de la page").ToArray();
        var position = await DisplayActionSheetAsync($"Position de « {label} »", "Annuler", null, choices);
        if (string.IsNullOrWhiteSpace(position) || position == "Annuler") return;
        if (position == "À la fin de la page")
        {
            await _viewModel.MovePageItemToEndAsync(itemType, itemId);
            return;
        }
        var selectedIndex = Array.IndexOf(choices, position);
        if (selectedIndex < 0 || selectedIndex >= targetItems.Count) return;
        var target = targetItems[selectedIndex];
        var targetId = target.Type == "Block" ? target.BlockId : target.FieldId;
        if (targetId is Guid id && id != Guid.Empty)
            await _viewModel.MovePageItemOnSelectedPageAsync(itemType, itemId, target.Type, id);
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
            if (!string.IsNullOrWhiteSpace(name))
                await _viewModel.AddBlockAsync(name);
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

    private async void OnBlockNameUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is not Entry { BindingContext: DynamicRecordBlockItem }) return;
        try
        {
            await _viewModel.SaveStructureAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modification non sauvegardée", exception.Message, "OK");
        }
    }

    private async void OnFieldNameUnfocused(object? sender, FocusEventArgs e)
    {
        if (sender is not Entry { BindingContext: DynamicRecordFieldItem }) return;
        try
        {
            await _viewModel.SaveStructureAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modification non sauvegardée", exception.Message, "OK");
        }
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
        if (!_viewModel.IsStructureEditing ||
            sender is not BindableObject { BindingContext: DynamicRecordBlockItem block })
        {
            e.Cancel = true;
            return;
        }

        if (block.IsStandaloneGroup)
        {
            // Standalone fields are page-level items; their own field row handles the drag.
            e.Cancel = true;
            return;
        }

        _draggedSourceBlock = block;
        block.IsDragSource = true;
        BeginReorderDrag("block", block.BlockDefinitionId);
        // Drop targets are validated lazily by the coordinator in DragOver.
        // Avoid toggling every page item and invalidating the MAUI visual tree.
        e.Data.Text = $"UltimateManager|block|{block.BlockDefinitionId}";
        e.Data.Properties["client-block-id"] = block.BlockDefinitionId.ToString();
    }

    private async void OnBlockDrop(object? sender, DropEventArgs e)
    {
        ResetDropTargetVisual();
        ResetTailDropZoneVisual();
        var dragText = await GetDragTextSafelyAsync(e);
        if (!_viewModel.IsStructureEditing) { EndReorderDrag(); return; }
        if (GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem target ||
            (!_dragCoordinator.IsActive && !target.IsDropTargetEnabled) ||
            (_dragCoordinator.IsActive && !_dragCoordinator.CanTargetBlock(
                target.BlockDefinitionId, target.Fields.FirstOrDefault()?.Id ?? Guid.Empty, target.IsStandaloneGroup)))        {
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
            if (TryGetPaletteItem(e, out var paletteKind, out var paletteType, out _) && paletteKind == "field")
            {
                e.Handled = true;
                var paletteItem = _viewModel.FieldPaletteItems.First(item => item.Type == paletteType);
                var label = await DisplayPromptAsync("Nouveau champ dans le bloc", "Nom du champ", "Ajouter", "Annuler", paletteItem.Label);
                if (label is not null && !target.IsStandaloneGroup)
                    await _viewModel.AddFieldAsync(target, paletteType, label.Trim());
                return;
            }

            // A standalone field is a page-level item and is moved like a block.
            if (TryGetGuid(e, dragText, "client-field-id", out var sourceFieldId) &&
                TryGetGuid(e, dragText, "client-field-block-id", out var sourceParentId))
            {
                if (sourceParentId != Guid.Empty)
                    return;

                var sourceField = _viewModel.EditableDynamicBlocks
                    .Where(block => block.IsStandaloneGroup)
                    .SelectMany(block => block.Fields)
                    .FirstOrDefault(field => field.Id == sourceFieldId);
                if (sourceField is null)
                    return;

                e.Handled = true;
                if (target.IsStandaloneGroup)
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

            if (!TryGetGuid(e, dragText, "client-block-id", out var sourceId))
                return;

            e.Handled = true;
            var source = _viewModel.EditableDynamicBlocks
                .FirstOrDefault(block => !block.IsStandaloneGroup && block.BlockDefinitionId == sourceId);
            if (source is null || source == target)
                return;

            if (target.IsStandaloneGroup)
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
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
        finally
        {
            EndReorderDrag();
        }
    }

    private void OnFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (!_viewModel.IsStructureEditing) { e.Cancel = true; return; }
        if (GetDropTargetBindingContext(sender) is not DynamicRecordFieldItem field)
        {
            EndReorderDrag();
            e.Cancel = true;
            return;
        }
        var block = _viewModel.FindBlock(field);
        if (block is null)
        {
            EndReorderDrag();
            return;
        }

        var parentBlockId = block.IsStandaloneGroup ? Guid.Empty : block.BlockDefinitionId;
        _draggedSourceField = field;
        field.IsDragSource = true;
        if (block.IsStandaloneGroup)
        {
            _draggedSourceBlock = block;
            block.IsDragSource = true;
        }
        _draggedFieldParentBlockId = parentBlockId;
        if (!block.IsStandaloneGroup)
        {
            _draggedFieldScopeBlock = block;
            block.IsFieldDropScopeActive = true;
        }
        if (block.IsStandaloneGroup)
        {
            // Standalone fields participate in page-level ordering, exactly like blocks.
            BeginReorderDrag("block", field.Id);
            // Standalone page targets are validated lazily during DragOver.
            e.Data.Text = $"UltimateManager|field|{field.Id}|{Guid.Empty}";
            e.Data.Properties["client-field-id"] = field.Id.ToString();
            e.Data.Properties["client-field-block-id"] = Guid.Empty.ToString();
            return;
        }

        BeginReorderDrag("field", field.Id, parentBlockId);
        ClearTrackedReorderTargets();
        SetBlockFieldEndDropTarget(block, true);
        // Sibling eligibility is checked per target; do not mutate every sibling.
        e.Data.Text = $"UltimateManager|field|{field.Id}|{parentBlockId}";
        e.Data.Properties["client-field-id"] = field.Id.ToString();
        e.Data.Properties["client-field-block-id"] = parentBlockId.ToString();
    }

    private void OnStandaloneFieldDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (!_viewModel.IsStructureEditing ||
            GetDropTargetBindingContext(sender) is not DynamicRecordBlockItem { IsStandaloneGroup: true, Fields.Count: > 0 } item)
        {
            e.Cancel = true;
            return;
        }

        var field = item.Fields[0];
        _draggedSourceBlock = item;
        _draggedSourceField = field;
        item.IsDragSource = true;
        field.IsDragSource = true;
        BeginReorderDrag("block", field.Id);
        // Standalone page targets are validated lazily during DragOver.
        _draggedFieldParentBlockId = Guid.Empty;
        e.Data.Text = $"UltimateManager|field|{field.Id}|{Guid.Empty}";
        e.Data.Properties["client-field-id"] = field.Id.ToString();
        e.Data.Properties["client-field-block-id"] = Guid.Empty.ToString();
    }

    private void OnReorderDropCompleted(object? sender, DropCompletedEventArgs e) =>
        EndReorderDrag();

    private async void OnFieldDrop(object? sender, DropEventArgs e)
    {
        ResetDropTargetVisual();
        ResetTailDropZoneVisual();
        var dragText = await GetDragTextSafelyAsync(e);
        if (!_viewModel.IsStructureEditing) { EndReorderDrag(); return; }
        if (GetDropTargetBindingContext(sender) is not DynamicRecordFieldItem target ||
            (!_dragCoordinator.IsActive && !target.IsDropTargetEnabled) ||
            (_dragCoordinator.IsActive && !_dragCoordinator.CanTargetField(
                target.Id, target.Definition.BlockDefinitionId)))
        {
            EndReorderDrag();
            return;
        }

        var targetBlock = _viewModel.FindBlock(target);
        if (targetBlock is null) { EndReorderDrag(); return; }

        if (!TryResolveInsertionEdge(sender, e, out var insertAfter))
        {
            EndReorderDrag();
            return;
        }

        try
        {
            if (TryGetPaletteItem(e, out var paletteKind, out var paletteType, out _) && paletteKind == "field")
            {
                e.Handled = true;
                var paletteItem = _viewModel.FieldPaletteItems.First(item => item.Type == paletteType);
                var label = await DisplayPromptAsync("Nouveau champ dans le bloc", "Nom du champ", "Ajouter", "Annuler", paletteItem.Label);
                if (label is not null)
                    await _viewModel.AddFieldAsync(targetBlock, paletteType, label.Trim());
                return;
            }

            if (!TryGetGuid(e, dragText, "client-field-id", out var sourceId) ||
                !TryGetGuid(e, dragText, "client-field-block-id", out var sourceBlockId))
                return;

            e.Handled = true;

            var source = _viewModel.EditableDynamicBlocks
                .SelectMany(block => block.Fields)
                .FirstOrDefault(field => field.Id == sourceId);
            var sourceBlock = source is null ? null : _viewModel.FindBlock(source);
            if (source is null || source == target || sourceBlock is null)
                return;

            if (sourceBlock.BlockDefinitionId != sourceBlockId)
                return;

            // Standalone fields are page-level items: they can be reordered only
            // against other standalone fields. Nested fields remain inside their
            // own block and can only be reordered with siblings in that block.
            if (sourceBlock.IsStandaloneGroup || targetBlock.IsStandaloneGroup)
            {
                if (!sourceBlock.IsStandaloneGroup || !targetBlock.IsStandaloneGroup)
                    return;
                await _viewModel.MovePageItemOnSelectedPageAsync(
                    "Field", source.Id, "Field", target.Id, placeAfter: insertAfter);
                return;
            }

            if (sourceBlock.BlockDefinitionId != targetBlock.BlockDefinitionId)
                return;

            var sourceIndex = sourceBlock.Fields.IndexOf(source);
            var targetIndexInCurrent = sourceBlock.Fields.IndexOf(target);
            if (sourceIndex < 0 || targetIndexInCurrent < 0)
                return;

            var desiredIndex = targetIndexInCurrent + (insertAfter ? 1 : 0);
            if (sourceIndex < desiredIndex)
                desiredIndex--;

            desiredIndex = Math.Clamp(desiredIndex, 0, sourceBlock.Fields.Count - 1);
            // One drag gesture is one SQLite transaction and one backup operation.
            await _viewModel.MoveFieldToIndexAsync(sourceBlock, source, desiredIndex);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
        finally
        {
            EndReorderDrag();
        }
    }

    private static async Task<string> GetDragTextSafelyAsync(DropEventArgs e)
    {
        try
        {
            return await e.Data.GetTextAsync() ?? string.Empty;
        }
        catch (Exception)
        {
            // Android may invalidate the native drag payload when a gesture is
            // cancelled or the target view is recycled. Treat it as a cancelled
            // drop instead of allowing an async-void event to crash the app.
            return string.Empty;
        }
    }

    private static bool TryGetPaletteItem(DropEventArgs e, out string kind, out FieldType type, out string label)
    {
        kind = string.Empty;
        type = default;
        label = string.Empty;
        if (!e.Data.Properties.TryGetValue("palette-item-kind", out var rawKind))
            return false;

        kind = rawKind?.ToString() ?? string.Empty;
        if (kind == "block")
            return true;

        return kind == "field" &&
            e.Data.Properties.TryGetValue("palette-field-type", out var rawType) &&
            Enum.TryParse(rawType?.ToString(), out type) &&
            e.Data.Properties.TryGetValue("palette-field-label", out var rawLabel) &&
            (label = rawLabel?.ToString() ?? string.Empty).Length > 0;
    }

    private static bool TryGetGuid(DropEventArgs e, string? dragText, string key, out Guid value)
    {
        value = Guid.Empty;
        if (e.Data.Properties.TryGetValue(key, out var raw) &&
            Guid.TryParse(raw?.ToString(), out value))
            return true;

        // Android can deliver the drag payload text while omitting custom properties.
        // The text payload is therefore the portable fallback for native drag-and-drop.
        var parts = (dragText ?? string.Empty).Split('|');
        if (parts.Length < 3 || !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal))
            return false;

        var index = key switch
        {
            "client-block-id" or "client-field-id" or "client-page-id" => 2,
            "client-field-block-id" => 3,
            _ => -1
        };
        return index >= 0 && index < parts.Length && Guid.TryParse(parts[index], out value);
    }

    private void OnReorderSurfaceDragOver(object? sender, DragEventArgs e)
    {
        if (!IsReorderDragActive || !_viewModel.IsStructureEditing)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        // The scroll surface tracks the pointer even between insertion targets.
        // Edge auto-scroll is driven by a throttled timer, not by every DragOver event.
        TrackDragPointer(e);
        e.AcceptedOperation = DataPackageOperation.Copy;
    }

    private void OnReorderSurfaceDragLeave(object? sender, DragEventArgs e) { }

    private void TrackDragPointer(DragEventArgs e)
    {
        if (!IsReorderDragActive || !_viewModel.IsStructureEditing)
            return;

        var position = e.GetPosition(ClientEditScrollView);
        if (position is null)
            return;

        _lastDragPointerY = position.Value.Y;
        var viewportHeight = ClientEditScrollView.Height;
        var edgeSize = Math.Min(96d, Math.Max(56d, viewportHeight * 0.14d));
        var isInsideEdgeZone = position.Value.Y < edgeSize ||
                               position.Value.Y > viewportHeight - edgeSize;

        // Do not keep a timer alive for the entire drag. Auto-scroll only runs
        // while the pointer is actually held in an edge activation zone.
        if (!isInsideEdgeZone)
        {
            _dragAutoScrollTimer?.Stop();
            _dragEdgeEnteredAt = DateTime.MinValue;
            return;
        }

        if (_dragAutoScrollTimer is null)
        {
            _dragAutoScrollTimer = Dispatcher.CreateTimer();
            _dragAutoScrollTimer.Interval = TimeSpan.FromMilliseconds(100);
            _dragAutoScrollTimer.Tick += OnDragAutoScrollTick;
        }

        if (!_dragAutoScrollTimer.IsRunning)
            _dragAutoScrollTimer.Start();
    }

    private async void OnDragAutoScrollTick(object? sender, EventArgs e)
    {
        if (_isDragScrollTickRunning)
            return;

        if (!IsReorderDragActive || !_viewModel.IsStructureEditing ||
            _lastDragPointerY is not double pointerY ||
            ClientEditScrollView.Height <= 0)
        {
            StopDragAutoScroll();
            return;
        }

        var viewportHeight = ClientEditScrollView.Height;
        var edgeSize = Math.Min(96d, Math.Max(56d, viewportHeight * 0.14d));
        var distanceIntoEdge = pointerY < edgeSize
            ? edgeSize - pointerY
            : pointerY > viewportHeight - edgeSize
                ? pointerY - (viewportHeight - edgeSize)
                : 0d;

        if (distanceIntoEdge <= 0)
        {
            _dragEdgeEnteredAt = DateTime.MinValue;
            return;
        }

        if (_dragEdgeEnteredAt == DateTime.MinValue)
        {
            _dragEdgeEnteredAt = DateTime.UtcNow;
            return;
        }

        // A short dwell prevents accidental scrolling when the pointer merely
        // passes through an edge. Velocity ramps with penetration into the edge.
        if ((DateTime.UtcNow - _dragEdgeEnteredAt).TotalMilliseconds < 140)
            return;

        var normalized = Math.Clamp(distanceIntoEdge / edgeSize, 0d, 1d);
        var velocity = 1d + (normalized * normalized * 7d);
        var direction = pointerY < edgeSize ? -1d : 1d;
        var maxScroll = Math.Max(0d, ClientEditScrollView.ContentSize.Height - viewportHeight);
        var targetY = Math.Clamp(
            ClientEditScrollView.ScrollY + (direction * velocity),
            0d,
            maxScroll);

        if (Math.Abs(targetY - ClientEditScrollView.ScrollY) < 0.5d)
            return;

        _isDragScrollTickRunning = true;
        try
        {
            // One non-animated scroll request every 100 ms, never overlapping.
            await ClientEditScrollView.ScrollToAsync(0, targetY, false);
        }
        catch (Exception)
        {
            StopDragAutoScroll();
        }
        finally
        {
            _isDragScrollTickRunning = false;
        }
    }

    private void StopDragAutoScroll()
    {
        _dragAutoScrollTimer?.Stop();
        _lastDragPointerY = null;
        _dragEdgeEnteredAt = DateTime.MinValue;
    }

    private void OnReorderSurfaceDrop(object? sender, DropEventArgs e)
    {
        // Dropping on a card body or blank surface is intentionally a no-op.
        EndReorderDrag();
    }

    private void OnInsertionZoneDragOver(object? sender, DragEventArgs e)
    {
        if (!_viewModel.IsStructureEditing)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        var targetContext = GetDropTargetBindingContext(sender);
        if (IsBlockDragActive &&
            (targetContext is not DynamicRecordBlockItem targetBlock ||
             (!_dragCoordinator.IsActive && !targetBlock.IsDropTargetEnabled) ||
             !_dragCoordinator.CanTargetBlock(targetBlock.BlockDefinitionId, targetBlock.Fields.FirstOrDefault()?.Id ?? Guid.Empty, targetBlock.IsStandaloneGroup)))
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
        SetDropTargetVisual(sender, true, ResolveDropInsertAfter(sender, e));
        if (GetDropTargetElement(sender) is Grid zone &&
            !ReferenceEquals(_activeInsertionZone, zone))
        {
            ResetInsertionZoneVisual();
            _activeInsertionZone = zone;
            if (GetInsertionIndicator(zone) is Border indicator)
            {
                indicator.BackgroundColor = Color.FromArgb("#2563EB");
                indicator.Stroke = new SolidColorBrush(Color.FromArgb("#1D4ED8"));
                indicator.StrokeThickness = 2;
                indicator.Opacity = 1;
                indicator.ScaleY = 1;
                if (indicator.Content is Label label)
                {
                    label.Text = "✓  Relâcher pour déposer";
                    label.TextColor = Colors.White;
                }
            }
        }
    }

    private void OnInsertionZoneDragLeave(object? sender, DragEventArgs e)
    {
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
        if (GetDropTargetElement(sender) is Grid zone &&
            ReferenceEquals(_activeInsertionZone, zone))
            ResetInsertionZoneVisual();
    }

    private void ResetInsertionZoneVisual()
    {
        if (_activeInsertionZone is null) return;
        var zone = _activeInsertionZone;
        _activeInsertionZone = null;
        if (GetInsertionIndicator(zone) is Border indicator)
        {
            indicator.BackgroundColor = Color.FromArgb("#EFF6FF");
            indicator.Stroke = new SolidColorBrush(Color.FromArgb("#BFDBFE"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            indicator.ScaleY = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "↕  Zone de dépôt";
                label.TextColor = Color.FromArgb("#1D4ED8");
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
        if (!_viewModel.IsStructureEditing)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        var targetContext = GetDropTargetBindingContext(sender);
        if (IsBlockDragActive &&
            (targetContext is not DynamicRecordBlockItem targetBlock ||
             (!_dragCoordinator.IsActive && !targetBlock.IsDropTargetEnabled) ||
             !_dragCoordinator.CanTargetBlock(targetBlock.BlockDefinitionId, targetBlock.Fields.FirstOrDefault()?.Id ?? Guid.Empty, targetBlock.IsStandaloneGroup)))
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

        // MAUI exposes Copy/Link/None; the app performs the structural move itself on drop.
        e.AcceptedOperation = DataPackageOperation.Copy;
        BeginReorderDrag();
        SetDropTargetVisual(sender, true, ResolveDropInsertAfter(sender, e));
    }

    private void OnDropTargetDragLeave(object? sender, DragEventArgs e)
    {
        SetDropTargetVisual(sender, false, false);
    }

    private void OnTailDropTargetDragOver(object? sender, DragEventArgs e)
    {
        if (!_viewModel.IsStructureEditing)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        var target = GetDropTargetElement(sender);
        var isPageEnd = target is Border { AutomationId: "PageEndInsertion" } && IsBlockDragActive;
        var isBlockEnd = IsFieldDragActive &&
            GetDropTargetBindingContext(sender) is DynamicRecordBlockItem targetBlock &&
            targetBlock.IsFieldEndDropTarget &&
            _dragCoordinator.CanTargetBlockEnd(targetBlock.BlockDefinitionId);
        if (!isPageEnd && !isBlockEnd)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        e.AcceptedOperation = DataPackageOperation.Copy;
        SetTailDropZoneVisual(sender, true);
    }

    private void OnTailDropTargetDragLeave(object? sender, DragEventArgs e)
    {
        SetTailDropZoneVisual(sender, false);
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
        target.HeightRequest = 44;
        if (GetTailInsertionIndicator(target) is Border indicator)
        {
            indicator.BackgroundColor = Color.FromArgb("#2563EB");
            indicator.Stroke = new SolidColorBrush(Color.FromArgb("#1D4ED8"));
            indicator.StrokeThickness = 2;
            indicator.Opacity = 1;
            if (indicator.Content is Label label)
            {
                label.Text = "✓  Relâcher pour déposer";
                label.TextColor = Colors.White;
            }
        }
    }

    private void ResetTailDropZoneVisual()
    {
        if (_activeTailDropZone is null)
            return;

        var target = _activeTailDropZone;
        _activeTailDropZone = null;
        target.HeightRequest = 10;
        if (GetTailInsertionIndicator(target) is Border indicator)
        {
            indicator.BackgroundColor = Color.FromArgb("#EFF6FF");
            indicator.Stroke = new SolidColorBrush(Color.FromArgb("#BFDBFE"));
            indicator.StrokeThickness = 1;
            indicator.Opacity = 1;
            indicator.ScaleY = 1;
            if (indicator.Content is Label label)
            {
                label.Text = target.AutomationId == "PageEndInsertion"
                    ? "↓  Déposer à la fin de la page"
                    : "↓  Déposer à la fin de ce bloc";
                label.TextColor = Color.FromArgb("#1D4ED8");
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
        if (_activeDropTargetOriginalMargin is null)
            _activeDropTargetOriginalMargin = target.Margin;

        // Open a full insertion gap on the chosen side. Animating the margin
        // lets MAUI reflow every neighbouring item rather than moving only
        // the dragged card or displaying a static line.
        var originalMargin = _activeDropTargetOriginalMargin.Value;
        const double insertionGap = 18;
        var targetMargin = new Thickness(
            originalMargin.Left,
            originalMargin.Top + (insertAfter ? 0 : insertionGap),
            originalMargin.Right,
            originalMargin.Bottom + (insertAfter ? insertionGap : 0));
        target.AbortAnimation("ReorderGap");
        // One layout pass avoids repeated full-stack measure/layout while Android
        // dispatches high-frequency drag events over a deeply nested BindableLayout.
        target.Margin = targetMargin;
        target.Opacity = 1;
        target.TranslationY = insertAfter ? 2 : -2;
        if (target is Border border)
        {
            border.StrokeThickness = 2;
            border.Stroke = new SolidColorBrush(Color.FromArgb("#2563EB"));
            border.BackgroundColor = Color.FromArgb("#EAF2FF");
        }
        else
        {
            target.BackgroundColor = Color.FromArgb("#EAF2FF");
        }
    }

    private void ResetDropTargetVisual()
    {        if (_activeDropTarget is Border border)
        {
            border.StrokeThickness = 1;
            border.Stroke = new SolidColorBrush(Color.FromArgb("#E5E7EB"));
            border.BackgroundColor = Colors.Transparent;
        }
        else if (_activeDropTarget is not null)
        {
            _activeDropTarget.BackgroundColor = Colors.Transparent;
        }

        if (_activeDropTarget is not null)
        {
            _activeDropTarget.AbortAnimation("ReorderGap");
            if (_activeDropTargetOriginalMargin is Thickness originalMargin)
                _activeDropTarget.Margin = originalMargin;
            _activeDropTarget.TranslationY = 0;
            _activeDropTarget.Scale = 1;
            _activeDropTarget.Opacity = 1;
        }

        _activeDropTargetOriginalMargin = null;
        _activeDropTarget = null;
        _activeDropInsertAfter = false;
    }

    // Drop targets cover the object for reliable Android hit-testing, but a
    // drop is accepted only in its top/bottom insertion bands. The middle of
    // an object is deliberately not a valid destination.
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
        if (block.IsFieldEndDropTarget == value) return;
        block.IsFieldEndDropTarget = value;
        if (value) _trackedFieldEndBlocks.Add(block);
        else _trackedFieldEndBlocks.Remove(block);
    }

    private void ClearTrackedReorderTargets()
    {
        foreach (var block in _trackedReorderBlocks) { block.IsDropTargetEnabled = false; block.IsReorderTarget = false; }
        _activeBlockInsertionTarget = null;
        _activeFieldInsertionTarget = null;
        foreach (var field in _trackedReorderFields) { field.IsDropTargetEnabled = false; field.IsReorderTarget = false; }
        foreach (var block in _trackedFieldEndBlocks) block.IsFieldEndDropTarget = false;
        _trackedReorderBlocks.Clear();
        _trackedReorderFields.Clear();
        _trackedFieldEndBlocks.Clear();
    }

    // Keep Android's native drag-shadow implementation. Rendering an entire nested
    // MAUI card through a custom View.DragShadowBuilder on the UI thread can stall
    // the Android drag-start handshake and trigger an Application Not Responding dialog.
    // The native default shadow is intentionally preferred until a lightweight,
    // independently rendered preview can be supplied.
    
    private void BeginReorderDrag(string? dragKind = null, Guid sourceId = default, Guid parentBlockId = default)
    {
        if (dragKind is not null)
        {
            var kind = string.Equals(dragKind, "block", StringComparison.Ordinal)
                ? DragCoordinator.DragKind.Block
                : DragCoordinator.DragKind.Field;
            _dragCoordinator.Begin(kind, sourceId, parentBlockId);
            IsBlockDragActive = kind == DragCoordinator.DragKind.Block;
            IsFieldDragActive = kind == DragCoordinator.DragKind.Field;
        }

        IsReorderDragActive = _dragCoordinator.IsActive;
    }

    private void EndReorderDrag()
    {
        // Always release the logical session even if Android has already detached
        // a native view while cancelling a drag. Cleanup must never leave the
        // editor stuck in reorder mode or throw from DropCompleted (async-void).
        StopDragAutoScroll();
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

            ResetDropTargetVisual();
            ResetInsertionZoneVisual();
            ResetTailDropZoneVisual();
            ClearTrackedReorderTargets();
        }
        finally
        {
            _dragCoordinator.End();
            IsReorderDragActive = false;
            IsBlockDragActive = false;
            IsFieldDragActive = false;
            _draggedFieldParentBlockId = Guid.Empty;
        }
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
            await _viewModel.PickDynamicLocationAsync(field);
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
                await _viewModel.FlushAutoSaveAsync();
                await _viewModel.SaveStructureAsync();
                if (!await _viewModel.SaveDynamicAsync())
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

        try
        {
            await _viewModel.FlushAutoSaveAsync();
        }
        catch (Exception exception)
        {
            if (!await DisplayAlertAsync("Modifications non sauvegardées", exception.Message, "Quitter quand même", "Rester"))
                return;
        }

        _viewModel.CancelDraft();
        await Shell.Current.GoToAsync("..");
    }

}
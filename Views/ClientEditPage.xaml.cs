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
    private readonly UltimateManager.Services.IClientService _clientService;
    private readonly UltimateManager.Services.IAutomaticBackupService _automaticBackupService;
    private readonly MeetingEditorPageFactory _meetingEditorPageFactory;
    private readonly TemplateClientSelectionPageFactory _selectionPageFactory;
    private bool _hasClientQuery;
    private bool _isPageActive;
    private bool _isOpeningLocationPicker;
    private DynamicRecordBlockItem? _insertTargetBlock;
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

    public bool IsPageEndDropZoneVisible => IsCopyModeActive;

    private sealed record ClipboardFieldSnapshot(string Label, FieldType Type, string OptionsJson, string ValueJson);
    private sealed record ClipboardBlockSnapshot(string Name, IReadOnlyList<ClipboardFieldSnapshot> Fields);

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
    /// pipeline used by contact sheets (locks and history).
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

    protected override void OnDisappearing()
    {
        _isPageActive = false;
        base.OnDisappearing();
    }

    private bool _allowLeave;

    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        _allowLeave = false;
        Shell.Current.Navigating -= OnShellNavigating;
        Shell.Current.Navigating += OnShellNavigating;
    }

    private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs e)
    {
        // Pushing a picker or a modal keeps the draft; only leaving the editor discards it.
        if (e.Source is ShellNavigationSource.Push or ShellNavigationSource.Insert ||
            Shell.Current.CurrentPage != this || Navigation.ModalStack.Count > 0)
            return;

        if (_allowLeave || !_viewModel.HasUnsavedChanges || !e.CanCancel)
        {
            Shell.Current.Navigating -= OnShellNavigating;
            return;
        }

        var deferral = e.GetDeferral();
        try
        {
            if (await DisplayAlertAsync("Modifications non enregistrées",
                    "Quitter sans enregistrer ? Les modifications seront perdues.", "Quitter", "Rester"))
                Shell.Current.Navigating -= OnShellNavigating;
            else
                e.Cancel();
        }
        finally
        {
            deferral.Complete();
        }
    }

    private async void OnTemplateChanged(object? sender, EventArgs e)
    {
        if (sender is Picker { SelectedItem: EntityTemplate template })
        {
            await _viewModel.SelectTemplateAsync(template);
        }
    }

    private void OnPageSwiped(object? sender, SwipedEventArgs e)
    {
        var pages = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var index = pages.FindIndex(page => page.Id == _viewModel.SelectedPageId);
        var target = index + (e.Direction == SwipeDirection.Left ? 1 : -1);
        if (index >= 0 && target >= 0 && target < pages.Count)
        {
            _viewModel.SelectPage(pages[target].Id);
        }
    }

    private void OnPageSelected(object? sender, EventArgs e)
    {
        if ((sender as BindableObject)?.BindingContext is not DynamicFormTemplatePage page)
            return;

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

    private async void OnPageOptionsClicked(object? sender, EventArgs e)
    {
        var actions = new List<string> { "Ajouter un élément…", "Copier la page", "Renommer", "Déplacer", "Supprimer", "Enregistrer la fiche comme modèle" };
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
            case "Ajouter un élément…": ShowAddElementSheet(null); break;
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

        await ShowMoveAsync(StructureElementRef.List(item.ListKey));
    }

    private async void OnBlockOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block } ||
            block.IsStandaloneGroup || !_viewModel.IsStructureEditing)
            return;
        // The required agenda section is movable/copyable, but cannot be deleted:
        // it anchors every appointment record and its custom detail fields.
        var actions = block.IsSystemRequired
            ? new[] { "Ajouter un champ…", "Déplacer vers…", "Copier", "Enregistrer comme modèle" }
            : new[] { "Ajouter un champ…", "Déplacer vers…", "Copier", "Enregistrer comme modèle", "Supprimer le bloc" };
        var selected = await DisplayActionSheetAsync(
            block.IsStandaloneGroup ? "Champ autonome" : $"Bloc « {block.Name} »",
            "Annuler",
            null,
            actions);

        if (selected == "Ajouter un champ…")
        {
            if (!block.IsSystemRequired)
                ShowAddElementSheet(block);
        }
        else if (selected == "Copier")
        {
            _clipboardBlock = new ClipboardBlockSnapshot(block.Name, block.Fields.Select(CaptureField).ToList());
            _clipboardField = null;
            IsCopyModeActive = true;
        }
        else if (selected == "Déplacer vers…")
			await ShowMoveAsync(StructureElementRef.Block(block.BlockDefinitionId));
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
                await ShowMoveAsync(StructureElementRef.Field(field.Id));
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
			await ShowMoveAsync(StructureElementRef.Field(field.Id));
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

    private void ShowAddElementSheet(DynamicRecordBlockItem? targetBlock)
    {
        if (!_viewModel.IsStructureEditing || _isAddingStructureItem)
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
			await ShowMoveAsync(StructureElementRef.Block(block.BlockDefinitionId));
	}

	private async void OnMoveFieldClicked(object? sender, EventArgs e)
	{
		if (sender is Button { BindingContext: DynamicRecordFieldItem field })
			await ShowMoveAsync(StructureElementRef.Field(field.Id));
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

    private readonly List<DynamicRecordBlockItem> _trackedFieldEndBlocks = [];

    // Keep Android's native drag-shadow implementation. Rendering an entire nested
    // MAUI card through a custom View.DragShadowBuilder on the UI thread can stall
    // the Android drag-start handshake and trigger an Application Not Responding dialog.
    // The native default shadow is intentionally preferred until a lightweight,
    // independently rendered preview can be supplied.
    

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

    private void OnUndoStructureClicked(object? sender, EventArgs e)
    {
        _viewModel.UndoStructure();
    }

    private void OnRedoStructureClicked(object? sender, EventArgs e)
    {
        _viewModel.RedoStructure();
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

            _allowLeave = true;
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
            if (_viewModel.HasUnsavedChanges && !await DisplayAlertAsync(
                    "Abandonner les changements de structure",
                    "Les modifications de structure non validées seront abandonnées. Les données déjà enregistrées du contact seront conservées.",
                    "Abandonner",
                    "Continuer l’édition"))
                return;

            try
            {
                await _viewModel.CancelStructureEditingAsync();
                _allowLeave = true;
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

        if (_viewModel.IsNewClient && _viewModel.HasUnsavedChanges && !await DisplayAlertAsync(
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
        _allowLeave = true;
        await Shell.Current.GoToAsync("..");
    }

}

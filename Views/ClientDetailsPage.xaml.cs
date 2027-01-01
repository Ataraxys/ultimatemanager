using UltimateManager.Models.DynamicForms;
using UltimateManager.Application.Abstractions;
using UltimateManager.ViewModels;
using UltimateManager.Services;

namespace UltimateManager.Views;

public partial class ClientDetailsPage : ContentPage, IQueryAttributable
{
    private readonly ClientDetailsViewModel _viewModel;
    private readonly MeetingEditorPageFactory _meetingEditorPageFactory;
    private readonly IClientService _clientService;
    private Guid _clientId;
    private Guid _loadedClientId;
    private bool _reloadOnAppearing;
    private bool _refreshAgendaHistoryOnAppearing;
    private bool _isNavigatingToChildPage;

    public ClientDetailsPage(
        ClientDetailsViewModel viewModel,
        MeetingEditorPageFactory meetingEditorPageFactory,
        IClientService clientService)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _meetingEditorPageFactory = meetingEditorPageFactory ?? throw new ArgumentNullException(nameof(meetingEditorPageFactory));
        _clientService = clientService ?? throw new ArgumentNullException(nameof(clientService));
        BindingContext = _viewModel;
    }

    private void OnAddFieldPaletteClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordBlockItem block } || !block.CanAddField)
            return;

        foreach (var item in _viewModel.EditableDynamicBlocks)
            item.IsFieldPaletteVisible = ReferenceEquals(item, block) && !block.IsFieldPaletteVisible;
    }

    private async void OnFieldPaletteItemClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: FieldPaletteItem item })
            return;

        DynamicRecordBlockItem? block = null;
        for (var element = (sender as Element)?.Parent; element is not null; element = element.Parent)
        {
            if (element is BindableObject { BindingContext: DynamicRecordBlockItem parentBlock })
            {
                block = parentBlock;
                break;
            }
        }

        if (block is null || !block.CanAddField)
            return;

        // Field identity is the stable Guid, never the display label.
        // View mode must allow anonymous fields just like the structure editor.
        try
        {
            await _viewModel.AddFieldToBlockAsync(block, item.Type, string.Empty);
            block.IsFieldPaletteVisible = false;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnToggleBlockLockClicked(object? sender, EventArgs e)
    {
        // The lock is rendered as a Grid with a TapGestureRecognizer (not a Button).
        // Resolve its binding context from the tapped visual element.
        if (sender is not BindableObject { BindingContext: DynamicRecordBlockItem block }) return;
        try
        {
            await _viewModel.ToggleBlockLockAsync(block);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK");
        }
    }

    protected override void OnDisappearing()
    {
        // Stop obsolete reads without interrupting an autosave or committed write.
        _viewModel.CancelPendingReads();
        if (Shell.Current is { } shell)
            shell.Navigating -= OnShellNavigating;
        base.OnDisappearing();
    }

    protected override bool OnBackButtonPressed()
    {
        if (_isNavigatingToChildPage || (!_viewModel.IsEditing && !_viewModel.HasPendingChanges))
            return base.OnBackButtonPressed();

        _ = HandleLeaveAsync();
        return true;
    }

    private async void OnShellNavigating(object? sender, ShellNavigatingEventArgs args)
    {
        if (_isNavigatingToChildPage || _isHandlingLeave || !args.CanCancel ||
            args.Source is not (ShellNavigationSource.Pop or ShellNavigationSource.PopToRoot) ||
            (!_viewModel.IsEditing && !_viewModel.HasPendingChanges))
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
            try
            {
                await Shell.Current.GoToAsync(target);
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Navigation impossible", exception.Message, "OK");
            }
        }
    }

    private bool _isHandlingLeave;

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
        if (!_viewModel.IsEditing)
            return true;

        // Recompute from the actual baseline before prompting. Unlocking a block
        // alone must never be treated as a content change.
        if (!_viewModel.RefreshPendingChangesState())
        {
            _viewModel.EndEditingWithoutChanges();
            return true;
        }

        var choice = await DisplayActionSheetAsync(
            "Modifications en attente",
            "Rester",
            null,
            "Enregistrer",
            "Abandonner");

        if (choice == "Rester" || string.IsNullOrWhiteSpace(choice))
            return false;

        if (choice == "Enregistrer")
        {
            if (!await _viewModel.SaveEditingAsync())
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(_viewModel.ValidationError)
                        ? "La sauvegarde n’a pas été confirmée."
                        : _viewModel.ValidationError);
            _reloadOnAppearing = true;
            return true;
        }

        if (choice == "Abandonner")
        {
            await _viewModel.CancelEditingAsync();
            _reloadOnAppearing = true;
            return true;
        }

        return false;
    }

    private void OnDynamicTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordFieldItem field } || !field.IsEditing)
        {
            return;
        }

        field.UpdateTextValue(e.NewTextValue);
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("id", out var value) && Guid.TryParse(value?.ToString(), out var id))
        {
            _clientId = id;
            if (_loadedClientId != id)
            {
                _reloadOnAppearing = false;
            }
        }
    }

    private async Task<bool> LoadAsync()
    {
        try
        {
            await _viewModel.LoadAsync(_clientId);
            _loadedClientId = _clientId;
            return true;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Chargement impossible", exception.Message, "OK");
            return false;
        }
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
        if (_clientId != Guid.Empty && (_reloadOnAppearing || _loadedClientId != _clientId))
        {
            if (await LoadAsync())
                _reloadOnAppearing = false;
        }
        else if (_loadedClientId != Guid.Empty && _refreshAgendaHistoryOnAppearing)
        {
            _refreshAgendaHistoryOnAppearing = false;
            try
            {
                await _viewModel.RefreshAgendaHistoryAsync();
            }
            catch (Exception exception) { await DisplayAlertAsync("Actualisation impossible", exception.Message, "OK"); }
        }
    }

    private void OnPageSwiped(object? sender, SwipedEventArgs e)
    {
        var pages = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
        var index = pages.FindIndex(page => page.Id == _viewModel.SelectedPageId);
        var offset = e.Direction == SwipeDirection.Left ? 1 : -1;
        var target = index + offset;
        if (index >= 0 && target >= 0 && target < pages.Count)
            _viewModel.SelectPage(pages[target].Id);
    }

    private void OnPageSelected(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: UltimateManager.Application.Abstractions.DynamicFormTemplatePage page })
            _viewModel.SelectPage(page.Id);
    }

    private async void OnPageMenuClicked(object? sender, EventArgs e)
    {
        try
        {
            const string addPage = "Ajouter une page…";
            const string addBlock = "Ajouter un bloc";
            const string addStandalone = "Ajouter un champ autonome…";
            const string renamePage = "Renommer cette page…";
            const string movePage = "Déplacer cette page…";
            const string copyPage = "Dupliquer cette page";
            const string deletePage = "Supprimer cette page";
            var action = await DisplayActionSheetAsync("Page", "Annuler", null,
                addPage, addBlock, addStandalone, renamePage, movePage, copyPage, deletePage);
            if (action == addPage)
            {
                var title = await DisplayPromptAsync(addPage, "Nom de la page (facultatif)", "Ajouter", "Annuler", initialValue: string.Empty);
                if (title is not null)
                    await _viewModel.AddPageFromMenuAsync(title.Trim());
                return;
            }
            if (action == addBlock)
            {
                var name = await DisplayPromptAsync(addBlock, "Nom du bloc", "Ajouter", "Annuler");
                if (!string.IsNullOrWhiteSpace(name))
                    await _viewModel.AddBlockFromMenuAsync(name.Trim());
                return;
            }
            if (action == renamePage)
            {
                var currentPage = _viewModel.Pages.FirstOrDefault(page => page.Id == _viewModel.SelectedPageId);
                if (currentPage is null) return;
                var title = await DisplayPromptAsync(renamePage, "Nom de la page", "Enregistrer", "Annuler", initialValue: currentPage.Title);
                if (!string.IsNullOrWhiteSpace(title))
                    await _viewModel.RenamePageFromMenuAsync(currentPage.Id, title.Trim());
                return;
            }
            if (action == movePage)
            {
                var currentPage = _viewModel.Pages.FirstOrDefault(page => page.Id == _viewModel.SelectedPageId);
                if (currentPage is null) return;
                var ordered = _viewModel.Pages.OrderBy(page => page.DisplayOrder).ToList();
                var currentIndex = ordered.FindIndex(page => page.Id == currentPage.Id);
                if (currentIndex < 0) return;
                var otherPages = ordered.Where(page => page.Id != currentPage.Id).ToList();
                var choices = otherPages
                    .Select(page => $"Avant : {page.Title}")
                    .Append("À la fin")
                    .ToArray();
                var selected = await DisplayActionSheetAsync($"Déplacer « {currentPage.Title} »", "Annuler", null, choices);
                var selectedIndex = Array.IndexOf(choices, selected);
                if (selectedIndex < 0) return;
                var targetIndex = selectedIndex == otherPages.Count
                    ? ordered.Count - 1
                    : ordered.FindIndex(page => page.Id == otherPages[selectedIndex].Id);
                if (selectedIndex < otherPages.Count && currentIndex < targetIndex)
                    targetIndex--;
                if (targetIndex < 0 || targetIndex == currentIndex) return;
                await _viewModel.MovePageFromMenuAsync(currentPage.Id, targetIndex - currentIndex);
                return;
            }
            if (action == copyPage)
            {
                var currentPage = _viewModel.Pages.FirstOrDefault(page => page.Id == _viewModel.SelectedPageId);
                if (currentPage is not null)
                    await _viewModel.CopyPageFromMenuAsync(currentPage.Id);
                return;
            }
            if (action == deletePage)
            {
                var currentPage = _viewModel.Pages.FirstOrDefault(page => page.Id == _viewModel.SelectedPageId);
                if (currentPage is null) return;
                var confirm = await DisplayAlertAsync(deletePage,
                    "Les éléments de cette page seront conservés et déplacés sur une page voisine. Continuer ?",
                    "Supprimer", "Annuler");
                if (confirm)
                    await _viewModel.DeletePageFromMenuAsync(currentPage.Id);
                return;
            }
            if (action != addStandalone)
                return;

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
                ["Document"] = FieldType.Document
            };
            var selectedType = await DisplayActionSheetAsync("Type de champ", "Annuler", null, fieldTypes.Keys.ToArray());
            if (selectedType is null || !fieldTypes.TryGetValue(selectedType, out var fieldType))
                return;
            var label = await DisplayPromptAsync("Nouveau champ", "Libellé (facultatif)", "Ajouter", "Annuler", initialValue: string.Empty);
            if (label is null)
                return;
            await _viewModel.AddStandaloneFieldFromMenuAsync(fieldType, label.Trim());
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Action impossible", exception.Message, "OK");
        }
    }

    private async Task ShowMoveMenuAsync(StructureElementRef element)
    {
        try
        {
            var containers = await _viewModel.GetMoveContainersFromMenuAsync(element);
            if (containers.Count == 0)
            {
                await DisplayAlertAsync("Déplacement", "Aucune autre position n’est disponible.", "OK");
                return;
            }

            var container = containers[0];
            if (containers.Count > 1)
            {
                var labels = containers.Select(item => item.Label).ToArray();
                var selected = await DisplayActionSheetAsync("Déplacer vers…", "Annuler", null, labels);
                var index = Array.IndexOf(labels, selected);
                if (index < 0) return;
                container = containers[index];
            }

            var positions = container.Choices.Select(item => item.Label).ToArray();
            var position = await DisplayActionSheetAsync("Nouvelle position", "Annuler", null, positions);
            var positionIndex = Array.IndexOf(positions, position);
            if (positionIndex < 0) return;

            await _viewModel.MoveStructureElementFromMenuAsync(container.Choices[positionIndex].Request);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Déplacement impossible", exception.Message, "OK");
        }
    }

    private async void OnBlockMenuClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordBlockItem block } ||
            block.IsStandaloneGroup || block.IsSystemRequired || block.IsAgendaWidget ||
            block.IsAgendaHistoryList ||
            block.Fields.Any(field => field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory))
            return;

        try
        {
            const string addField = "Ajouter un champ…";
            const string moveBlock = "Déplacer vers…";
            const string copyBlock = "Dupliquer le bloc";
            const string deleteBlock = "Supprimer le bloc";
            var action = await DisplayActionSheetAsync($"Bloc « {block.Name} »", "Annuler", null, addField, moveBlock, copyBlock, deleteBlock);
            if (action == moveBlock)
            {
                await ShowMoveMenuAsync(StructureElementRef.Block(block.BlockDefinitionId));
                return;
            }
            if (action == copyBlock)
            {
                await _viewModel.CopyBlockFromMenuAsync(block.BlockDefinitionId);
                return;
            }
            if (action == deleteBlock)
            {
                if (!await DisplayAlertAsync(
                    "Supprimer ce bloc ?",
                    "Le bloc, ses champs et les valeurs associées seront retirés de cette fiche. Cette action est irréversible.",
                    "Supprimer",
                    "Annuler"))
                    return;

                await _viewModel.DeleteBlockFromMenuAsync(block.BlockDefinitionId);
                return;
            }
            if (action != addField) return;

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
                ["Document"] = FieldType.Document
            };
            var selectedType = await DisplayActionSheetAsync(
                "Type de champ", "Annuler", null, fieldTypes.Keys.ToArray());
            if (selectedType is null || !fieldTypes.TryGetValue(selectedType, out var fieldType))
                return;

            var label = await DisplayPromptAsync(
                "Nouveau champ", "Libellé (facultatif)", "Ajouter", "Annuler", initialValue: string.Empty);
            if (label is null)
                return;

            await _viewModel.AddFieldFromMenuAsync(block.BlockDefinitionId, fieldType, label.Trim());
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Action impossible", exception.Message, "OK");
        }
    }

    private async void OnFieldMenuClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field } ||
            field.IsStructureProtected || field.IsMeetings || field.IsAgendaHistory || field.IsLegacyAgendaField)
            return;

        DynamicRecordBlockItem? block = null;
        for (var element = (sender as Element)?.Parent; element is not null; element = element.Parent)
        {
            if (element is BindableObject { BindingContext: DynamicRecordBlockItem parentBlock })
            {
                block = parentBlock;
                break;
            }
        }
        if (block is null || block.IsSystemRequired || block.IsAgendaWidget || block.IsAgendaHistoryList)
            return;

        try
        {
            const string move = "Déplacer vers…";
            const string copy = "Dupliquer le champ";
            const string delete = "Supprimer le champ";
            var action = await DisplayActionSheetAsync($"Champ « {field.Label} »", "Annuler", null, move, copy, delete);
            if (action == move)
            {
                await ShowMoveMenuAsync(StructureElementRef.Field(field.Id));
                return;
            }
            if (action == copy)
            {
                if (block.IsStandaloneGroup)
                    await _viewModel.CopyStandaloneFieldFromMenuAsync(field.Id);
                else
                    await _viewModel.CopyFieldFromMenuAsync(block.BlockDefinitionId, field.Id);
                return;
            }
            if (action != delete) return;
            if (!await DisplayAlertAsync("Supprimer ce champ ?", "Cette action retire le champ et sa valeur de la fiche.", "Supprimer", "Annuler"))
                return;

            if (block.IsStandaloneGroup)
                await _viewModel.DeleteStandaloneFieldFromMenuAsync(field.Id);
            else
                await _viewModel.DeleteFieldFromMenuAsync(block.BlockDefinitionId, field.Id);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Action impossible", exception.Message, "OK");
        }
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        _reloadOnAppearing = true;
        _isNavigatingToChildPage = true;
        try
        {
            await Shell.Current.GoToAsync($"ClientEditPage?id={_clientId}&mode=structure");
        }
        catch
        {
            _isNavigatingToChildPage = false;
            throw;
        }
    }

    private async void OnCancelEditClicked(object? sender, EventArgs e)
    {
        try
        {
            if (_viewModel.RefreshPendingChangesState())
            {
                var discard = await DisplayAlertAsync(
                    "Annuler les modifications",
                    "Toutes les valeurs modifiées depuis l’ouverture des cadenas seront restaurées.",
                    "Abandonner",
                    "Continuer la modification");
                if (!discard)
                    return;
            }

            if (_viewModel.IsEditing && !_viewModel.HasPendingChanges)
                _viewModel.EndEditingWithoutChanges();
            else
                await _viewModel.CancelEditingAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Annulation impossible", exception.Message, "OK");
        }
    }

    private async void OnSaveEditClicked(object? sender, EventArgs e)
    {
        try
        {
            var saved = await _viewModel.SaveEditingAsync();
            if (!saved)
            {
                await DisplayAlertAsync("Enregistrement impossible",
                    string.IsNullOrWhiteSpace(_viewModel.ValidationError)
                        ? "Les modifications n’ont pas pu être enregistrées."
                        : _viewModel.ValidationError,
                    "OK");
                return;
            }

            // La route Shell peut conserver cette page et son ViewModel en mémoire.
            // Forcer une relecture SQLite au prochain retour sur la fiche évite d’afficher
            // un état ancien après fermeture puis réouverture du même contact.
            _reloadOnAppearing = true;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnPickClientLocationClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.PickClientLocationAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Localisation impossible", exception.Message, "OK");
        }
    }

    private async void OnCallDynamicFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordFieldItem field })
            return;

        try
        {
            await _viewModel.CallDynamicFieldAsync(field);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Appel indisponible", exception.Message, "OK");
        }
    }

    private async void OnSendSmsClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordFieldItem field })
            return;

        try
        {
            await _viewModel.SendSmsAsync(field);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("SMS indisponible", exception.Message, "OK");
        }
    }

    private async void OnOpenWhatsAppClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordFieldItem field })
            return;

        try
        {
            await _viewModel.OpenWhatsAppChatAsync(field);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("WhatsApp indisponible", exception.Message, "OK");
        }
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
            try
            {
                await _viewModel.PickLocationAsync(field);
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Localisation impossible", exception.Message, "OK");
            }
        }
    }

    private async void OnOpenMapClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
        {
            await _viewModel.OpenInMapAsync(field);
        }
    }

    private async void OnOpenDocumentClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field } ||
            string.IsNullOrWhiteSpace(field.DocumentPath)) return;
        var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
        if (!DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, field.DocumentPath) ||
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
            var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
            Directory.CreateDirectory(documentsDirectory);
            var destination = DocumentStoragePath.CreateDestinationPath(documentsDirectory, file.FileName);
            await using var source = await file.OpenReadAsync();
            await DocumentStoragePath.CopyToFileAsync(source, destination);
            field.DocumentPath = destination;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Import impossible", exception.Message, "OK");
        }
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) =>
        await OpenMeetingEditorAsync(null);

    private async void OnToggleAgendaHistoryClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.ToggleAgendaHistoryExpandedAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Historique indisponible", exception.Message, "OK");
        }
    }

    private async void OnAgendaHistoryPreviewRecordTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryPreviewItem item } ||
            item.RecordId == Guid.Empty || _clientId == Guid.Empty)
            return;

        _isNavigatingToChildPage = true;
        try
        {
            await Shell.Current.GoToAsync(
                $"{nameof(AgendaHistoryDetailPage)}?contactId={_clientId}&recordId={item.RecordId}");
        }
        catch
        {
            _isNavigatingToChildPage = false;
            throw;
        }
    }

    private async void OnOpenAgendaHistoryClicked(object? sender, EventArgs e)
    {
        if (_clientId == Guid.Empty)
            return;

        _isNavigatingToChildPage = true;
        _refreshAgendaHistoryOnAppearing = true;
        try
        {
            await Shell.Current.GoToAsync($"{nameof(AgendaHistoryPage)}?contactId={_clientId}");
        }
        catch
        {
            _isNavigatingToChildPage = false;
            throw;
        }
    }

    private async void OnConfigureAgendaListClicked(object? sender, EventArgs e)
    {
        if (_clientId == Guid.Empty)
            return;

        _isNavigatingToChildPage = true;
        try
        {
            await Shell.Current.GoToAsync($"{nameof(ListDisplayEditorPage)}?contactId={_clientId}");
        }
        catch
        {
            _isNavigatingToChildPage = false;
            throw;
        }
    }

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: UltimateManager.Models.Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId)
    {
        try
        {
            var page = await _meetingEditorPageFactory.CreateAsync(
                meetingId,
                contactId: _clientId,
                initialDate: null,
                onChanged: async () =>
                {
                    await _viewModel.RefreshMeetingsAsync();
                    await _viewModel.RefreshAgendaHistoryAsync();
                });
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Rendez-vous indisponible", exception.Message, "OK");
        }
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (_viewModel.CurrentClient is null ||
            !await DisplayAlertAsync("Supprimer le client", $"Supprimer {_viewModel.CurrentClient.FullName} ?", "Supprimer", "Annuler"))
        {
            return;
        }

        await _clientService.DeleteAsync(_clientId);
        await Shell.Current.GoToAsync("..");
    }
}

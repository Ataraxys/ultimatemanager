using UltimateManager.Models.DynamicForms;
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

        var label = await DisplayPromptAsync(
            "Nouveau champ",
            "Nom du champ",
            "Ajouter",
            "Annuler",
            item.Label,
            maxLength: 80);

        if (string.IsNullOrWhiteSpace(label))
            return;

        try
        {
            await _viewModel.AddFieldToBlockAsync(block, item.Type, label.Trim());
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

    protected override async void OnDisappearing()
    {
        try { await _viewModel.FlushAutoSaveAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK"); }
        base.OnDisappearing();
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
        if (_clientId != Guid.Empty && (_reloadOnAppearing || _loadedClientId != _clientId))
        {
            if (await LoadAsync())
                _reloadOnAppearing = false;
        }
        else if (_loadedClientId != Guid.Empty)
        {
            try
            {
                await _viewModel.RefreshMeetingsAsync();
                await _viewModel.RefreshWhatsAppGroupsAsync();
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

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        _reloadOnAppearing = true;
        await Shell.Current.GoToAsync($"ClientEditPage?id={_clientId}&mode=structure");
    }

    private async void OnCancelEditClicked(object? sender, EventArgs e)
    {
        await _viewModel.CancelEditingAsync();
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
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
        {
            await _viewModel.CallDynamicFieldAsync(field);
        }
    }

    private async void OnSendSmsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field })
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
        if (sender is not Button { BindingContext: DynamicRecordFieldItem field })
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
                onChanged: () => _viewModel.RefreshMeetingsAsync());
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Rendez-vous indisponible", exception.Message, "OK");
        }
    }

    private async void OnCreateWhatsAppGroupClicked(object? sender, EventArgs e)
    {
        var name = await DisplayPromptAsync("Nouveau groupe WhatsApp", "Nom du groupe", "Continuer", "Annuler", maxLength: 120);
        if (string.IsNullOrWhiteSpace(name)) return;
        var description = await DisplayPromptAsync("Description", "Description facultative", "Continuer", "Ignorer", maxLength: 1000);
        var inviteUrl = await DisplayPromptAsync("Lien d’invitation", "Collez le lien https://chat.whatsapp.com/…", "Créer", "Annuler");
        if (string.IsNullOrWhiteSpace(inviteUrl)) return;

        try
        {
            await _viewModel.CreateWhatsAppGroupAsync(name, description ?? string.Empty, inviteUrl);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Création impossible", exception.Message, "OK");
        }
    }

    private async void OnAssociateWhatsAppGroupClicked(object? sender, EventArgs e)
    {
        try
        {
            var groups = await _viewModel.GetAvailableWhatsAppGroupsAsync();
            if (groups.Count == 0)
            {
                await DisplayAlertAsync("Aucun groupe disponible", "Créez d’abord un groupe WhatsApp ou associez ce contact depuis une autre fiche.", "OK");
                return;
            }

            var selected = await DisplayActionSheet("Associer un groupe", "Annuler", null,
                groups.Select(group => group.Name).ToArray());
            var group = groups.FirstOrDefault(item => item.Name == selected);
            if (group is not null) await _viewModel.AddWhatsAppGroupAsync(group.Id);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Association impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenWhatsAppGroupClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: UltimateManager.Domain.Entities.WhatsAppGroup group }) return;
        try { await _viewModel.OpenWhatsAppGroupAsync(group); }
        catch (Exception exception) { await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK"); }
    }

    private async void OnRemoveWhatsAppGroupClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: UltimateManager.Domain.Entities.WhatsAppGroup group }) return;
        if (!await DisplayAlertAsync("Retirer le groupe", $"Retirer « {group.Name} » de ce contact ? Le groupe et ses autres associations seront conservés.", "Retirer", "Annuler"))
            return;
        try { await _viewModel.RemoveWhatsAppGroupAsync(group); }
        catch (Exception exception) { await DisplayAlertAsync("Retrait impossible", exception.Message, "OK"); }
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

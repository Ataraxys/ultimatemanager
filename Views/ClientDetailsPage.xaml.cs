using UltimateManager.Models.DynamicForms;
using UltimateManager.ViewModels;
using Microsoft.Extensions.DependencyInjection;

namespace UltimateManager.Views;

public partial class ClientDetailsPage : ContentPage, IQueryAttributable
{
    private readonly ClientDetailsViewModel _viewModel;
    private Guid _clientId;
    private Guid _loadedClientId;
    private bool _reloadOnAppearing;

    public ClientDetailsPage()
    {
        InitializeComponent();
        _viewModel = App.Services.GetRequiredService<ClientDetailsViewModel>();
        BindingContext = _viewModel;
    }

    private async void OnBlockLockClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordBlockItem block })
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

    private async void OnAddFieldToBlockClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordBlockItem block } || block.IsStandaloneGroup)
            return;

        var choices = new[]
        {
            ("Texte court", UltimateManager.Domain.Enums.FieldType.ShortText),
            ("Commentaire", UltimateManager.Domain.Enums.FieldType.Comment),
            ("Texte long", UltimateManager.Domain.Enums.FieldType.LongText),
            ("Nombre", UltimateManager.Domain.Enums.FieldType.Number),
            ("Date", UltimateManager.Domain.Enums.FieldType.Date),
            ("Téléphone", UltimateManager.Domain.Enums.FieldType.Phone),
            ("Adresse", UltimateManager.Domain.Enums.FieldType.Address),
            ("E-mail", UltimateManager.Domain.Enums.FieldType.Email),
            ("Liste déroulante", UltimateManager.Domain.Enums.FieldType.Dropdown),
            ("Case à cocher", UltimateManager.Domain.Enums.FieldType.Checkbox)
        };

        var selected = await DisplayActionSheetAsync("Ajouter un champ", "Annuler", null, choices.Select(item => item.Item1).ToArray());
        var choice = choices.FirstOrDefault(item => item.Item1 == selected);
        if (string.IsNullOrWhiteSpace(selected) || choice == default)
            return;

        var label = await DisplayPromptAsync("Nom du champ", "Saisissez son libellé :", "Ajouter", "Annuler", "Ex. : Commentaire complémentaire");
        if (string.IsNullOrWhiteSpace(label))
            return;

        try
        {
            await _viewModel.AddFieldToBlockAsync(block, choice.Item2, label.Trim());
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ajout impossible", exception.Message, "OK");
        }
    }

    private async void OnDeleteDynamicFieldClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: DynamicRecordFieldItem field })
            return;

        var block = _viewModel.EditableDynamicBlocks.FirstOrDefault(item => item.Fields.Contains(field));
        if (block is null || !block.IsUnlocked)
            return;

        if (!await DisplayAlertAsync("Supprimer le champ", $"Supprimer « {field.Label} » et sa valeur ?", "Supprimer", "Annuler"))
            return;

        try
        {
            await _viewModel.DeleteFieldFromBlockAsync(block, field);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Suppression impossible", exception.Message, "OK");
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

    protected override async void OnDisappearing()
    {
        try { await _viewModel.FlushAutoSaveAsync(); }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Sauvegarde impossible", exception.Message, "OK");
        }
        base.OnDisappearing();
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
            try { await _viewModel.RefreshMeetingsAsync(); }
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
        try
        {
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
        if (sender is Button { BindingContext: DynamicRecordFieldItem field })
        {
            await _viewModel.CallDynamicFieldAsync(field);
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

        var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
        Directory.CreateDirectory(documentsDirectory);
        var destination = Path.Combine(documentsDirectory, $"{Guid.NewGuid()}_{file.FileName}");
        await using var source = await file.OpenReadAsync();
        await using var target = File.Create(destination);
        await source.CopyToAsync(target);
        field.DocumentPath = destination;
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
            var viewModel = App.Services.GetRequiredService<MeetingEditorViewModel>();
            var page = new MeetingEditorPage(viewModel, () => _viewModel.RefreshMeetingsAsync());
            await viewModel.LoadAsync(meetingId, _clientId);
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

        var service = App.Services.GetRequiredService<Services.IClientService>();
        await service.DeleteAsync(_clientId);
        await Shell.Current.GoToAsync("..");
    }
}

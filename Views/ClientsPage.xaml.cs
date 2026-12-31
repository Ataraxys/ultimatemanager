using UltimateManager.ViewModels;
using UltimateManager.Models;

namespace UltimateManager.Views;

public partial class ClientsPage : ContentPage
{
    private readonly ClientsViewModel _viewModel;

    public ClientsPage(ClientsViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        _viewModel.ClientSelected += OnClientSelected;
        _viewModel.AddRequested += OnAddRequested;
    }

    private async void OnEditTagsClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: Client client })
            return;

        var picker = new TagSelectionPage(
            $"Tags de {client.FullName}",
            _viewModel.AvailableTags,
            _viewModel.GetClientTags(client),
            allowMultiple: true,
            onSave: tags => _viewModel.UpdateClientTagsAsync(client, tags));
        await Navigation.PushModalAsync(CreateTagNavigation(picker));
    }

    private async void OnTagFilterClicked(object? sender, EventArgs e)
    {
        var selected = string.IsNullOrWhiteSpace(_viewModel.SelectedTag) ||
                       _viewModel.SelectedTag == "Tous les tags"
            ? Array.Empty<string>()
            : new[] { _viewModel.SelectedTag };

        var picker = new TagSelectionPage(
            "Filtrer par tag",
            _viewModel.AvailableTags,
            selected,
            allowMultiple: false,
            onSave: tags =>
            {
                _viewModel.SetTagFilter(tags.FirstOrDefault());
                return Task.CompletedTask;
            });
        await Navigation.PushModalAsync(CreateTagNavigation(picker));
    }

    private static NavigationPage CreateTagNavigation(Page page)
    {
        var navigation = new NavigationPage(page);
        navigation.SetDynamicResource(NavigationPage.BarBackgroundColorProperty, "Accent");
        navigation.SetDynamicResource(NavigationPage.BarTextColorProperty, "OnAccent");
        return navigation;
    }

    private async void OnToolsClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("ToolsPage");

    private async void OnSortClicked(object? sender, EventArgs e)
    {
        var selected = await DisplayActionSheetAsync("Trier les contacts", "Annuler", null, _viewModel.SortOptions.ToArray());
        if (!string.IsNullOrWhiteSpace(selected) && selected != "Annuler")
            _viewModel.SelectedSortOption = selected;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    private async void OnAddRequested(object? sender, EventArgs e)
    {
        var action = await DisplayActionSheetAsync(
            "Ajouter des contacts",
            "Annuler",
            null,
            "Créer un contact",
            "Importer depuis le téléphone");

        if (action == "Créer un contact")
        {
            _viewModel.InvalidateDirectoryCache();
            await Shell.Current.GoToAsync(nameof(ClientEditPage));
        }
        else if (action == "Importer depuis le téléphone")
        {
            _viewModel.InvalidateDirectoryCache();
            await Shell.Current.GoToAsync(nameof(ContactImportPage));
        }
    }

    private async void OnClientSelected(object? sender, Client client)
    {
        // The details workflow can edit contact-level fields; refresh the directory on return.
        _viewModel.InvalidateDirectoryCache();
        await Shell.Current.GoToAsync($"ClientDetailsPage?id={client.Id}");
    }

    private async void OnClientTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: Client client })
            await _viewModel.SelectCommand.ExecuteAsync(client);
    }

    private async void OnCallInvoked(object? sender, EventArgs e)
    {
        if (sender is not SwipeItem { BindingContext: Client client } ||
            string.IsNullOrWhiteSpace(client.PhoneNumber))
            return;

        try
        {
            PhoneDialer.Default.Open(client.PhoneNumber);
        }
        catch
        {
            await DisplayAlertAsync("Appel indisponible", "Impossible de lancer l’appel depuis cet appareil.", "OK");
        }
    }

    private async void OnEmailInvoked(object? sender, EventArgs e)
    {
        if (sender is not SwipeItem { BindingContext: Client client } ||
            string.IsNullOrWhiteSpace(client.Email))
            return;

        try
        {
            if (!Email.Default.IsComposeSupported)
            {
                await DisplayAlertAsync("E-mail indisponible", "Aucune application de messagerie n’est disponible.", "OK");
                return;
            }

            await Email.Default.ComposeAsync(new EmailMessage
            {
                To = [client.Email],
                Subject = string.Empty
            });
        }
        catch
        {
            await DisplayAlertAsync("E-mail indisponible", "Impossible d’ouvrir votre application de messagerie.", "OK");
        }
    }

    private async void OnDeleteInvoked(object? sender, EventArgs e)
    {
        if (sender is SwipeItem { BindingContext: Client client } &&
            await DisplayAlertAsync("Supprimer le contact", $"Supprimer {client.FullName} ?", "Supprimer", "Annuler"))
            await _viewModel.DeleteCommand.ExecuteAsync(client);
    }
}
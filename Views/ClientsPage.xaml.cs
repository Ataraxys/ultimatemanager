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

    private async void OnAddRequested(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("ClientEditPage");

    private async void OnClientSelected(object? sender, Client client) =>
        await Shell.Current.GoToAsync($"ClientDetailsPage?id={client.Id}");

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
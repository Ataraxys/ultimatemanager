using UltimateManager.ViewModels;
using UltimateManager.Models;

namespace UltimateManager.Views;

public partial class ClientsPage : ContentPage
{
    private readonly ClientsViewModel _viewModel;
    private bool _hasLoaded;
    private bool _needsRefresh = true;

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

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_hasLoaded || _needsRefresh)
        {
            _needsRefresh = false;
            await _viewModel.LoadCommand.ExecuteAsync(null);
            _hasLoaded = true;
        }
    }

    private async void OnAddRequested(object? sender, EventArgs e)
    {
        _needsRefresh = true;
        await Shell.Current.GoToAsync("ClientEditPage");
    }

    private async void OnClientSelected(object? sender, Client client)
    {
        _needsRefresh = true;
        await Shell.Current.GoToAsync($"ClientDetailsPage?id={client.Id}");
    }

    private async void OnClientTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: Client client })
            await _viewModel.SelectCommand.ExecuteAsync(client);
    }

    private async void OnDeleteInvoked(object? sender, EventArgs e)
    {
        if (sender is SwipeItem { BindingContext: Client client } &&
            await DisplayAlertAsync("Supprimer le contact", $"Supprimer {client.FullName} ?", "Supprimer", "Annuler"))
            await _viewModel.DeleteCommand.ExecuteAsync(client);
    }
}
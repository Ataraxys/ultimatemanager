using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientsViewModel(IClientService clientService) : ObservableObject
{
    private readonly IClientService _clientService = clientService;
    private CancellationTokenSource? _searchCancellation;

    public ObservableCollection<Client> Clients { get; } = [];

    public event EventHandler? AddRequested;

    public event EventHandler<Client>? ClientSelected;

    public event EventHandler? ImportRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoClients))]
    private bool isLoading;

    [ObservableProperty]
    private string searchText = string.Empty;

    public bool HasNoClients => !IsLoading && Clients.Count == 0;

    partial void OnSearchTextChanged(string value)
    {
        _ = SearchAsync();
    }

    [RelayCommand]
    private Task ImportAsync()
    {
        ImportRequested?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task AddAsync()
    {
        AddRequested?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private Task SelectAsync(Client client)
    {
        ClientSelected?.Invoke(this, client);
        return Task.CompletedTask;
    }

    [RelayCommand]
    private async Task DeleteAsync(Client client)
    {
        if (IsLoading)
        {
            return;
        }

        await _clientService.DeleteAsync(client.Id);
        Clients.Remove(client);
        OnPropertyChanged(nameof(HasNoClients));
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var query = StartQuery();
        try
        {
            IsLoading = true;
            var clients = string.IsNullOrWhiteSpace(SearchText)
                ? await _clientService.GetAllAsync(query.Token)
                : await _clientService.SearchAsync(SearchText.Trim(), query.Token);

            if (!query.IsCancellationRequested)
                ReplaceClients(clients);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            CompleteQuery(query);
        }
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        var query = StartQuery();
        try
        {
            IsLoading = true;
            // Avoid a SQLite query for every key typed in the search bar.
            await Task.Delay(250, query.Token);
            var clients = string.IsNullOrWhiteSpace(SearchText)
                ? await _clientService.GetAllAsync(query.Token)
                : await _clientService.SearchAsync(SearchText.Trim(), query.Token);

            if (!query.IsCancellationRequested)
                ReplaceClients(clients);
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            CompleteQuery(query);
        }
    }

    private CancellationTokenSource StartQuery()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        return _searchCancellation;
    }

    private void CompleteQuery(CancellationTokenSource query)
    {
        if (ReferenceEquals(_searchCancellation, query))
        {
            IsLoading = false;
            _searchCancellation = null;
        }
        query.Dispose();
    }

    private void ReplaceClients(IEnumerable<Client> clients)
    {
        Clients.Clear();
        foreach (var client in clients)
        {
            Clients.Add(client);
        }

        OnPropertyChanged(nameof(HasNoClients));
    }
}

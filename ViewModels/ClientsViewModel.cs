using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientsViewModel(IClientService clientService, IDynamicFormService dynamicFormService) : ObservableObject
{
    private readonly IClientService _clientService = clientService;
    private readonly IDynamicFormService _dynamicFormService = dynamicFormService;
    private CancellationTokenSource? _searchCancellation;
    private long _operationVersion;

    public ObservableCollection<Client> Clients { get; } = [];

    public event EventHandler? AddRequested;

    public event EventHandler<Client>? ClientSelected;

    public event EventHandler? ImportRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoClients))]
    private bool isLoading;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string searchError = string.Empty;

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

        try
        {
            await _clientService.DeleteAsync(client.Id);
            Clients.Remove(client);
            OnPropertyChanged(nameof(HasNoClients));
            SearchError = string.Empty;
        }
        catch (Exception)
        {
            SearchError = "La suppression du contact n'a pas pu être confirmée. Actualisez le répertoire avant de réessayer.";
            try
            {
                ReplaceClients(await _clientService.GetAllAsync());
            }
            catch
            {
                // Keep the current list visible when even the recovery read is unavailable.
            }
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        var operationVersion = Interlocked.Increment(ref _operationVersion);
        var previousSearch = Interlocked.Exchange(ref _searchCancellation, null);
        previousSearch?.Cancel();

        try
        {
            IsLoading = true;
            SearchError = string.Empty;
            var clients = await _clientService.GetAllAsync();
            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                ReplaceClients(clients);
            }
        }
        catch (OperationCanceledException)
        {
            // A page reload may cancel an overlapping search.
        }
        catch (Exception)
        {
            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                SearchError = "Impossible de charger les contacts. Réessayez dans un instant.";
            }
        }
        finally
        {
            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                IsLoading = false;
            }
        }
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        var operationVersion = Interlocked.Increment(ref _operationVersion);
        var currentSearch = new CancellationTokenSource();
        var previousSearch = Interlocked.Exchange(ref _searchCancellation, currentSearch);
        previousSearch?.Cancel();
        var cancellationToken = currentSearch.Token;

        try
        {
            IsLoading = true;
            SearchError = string.Empty;
            // Debounce keystrokes so a fast typist does not queue repeated SQLite reads.
            await Task.Delay(250, cancellationToken);
            var clients = string.IsNullOrWhiteSpace(SearchText)
                ? await _clientService.GetAllAsync(cancellationToken)
                : await _clientService.SearchAsync(SearchText.Trim(), cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                ReplaceClients(clients);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer query superseded this one; stale results must never replace it.
        }
        catch (Exception)
        {
            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                SearchError = "La recherche a échoué. Réessayez dans un instant.";
            }
        }
        finally
        {
            if (ReferenceEquals(Volatile.Read(ref _searchCancellation), currentSearch))
            {
                Interlocked.CompareExchange(ref _searchCancellation, null, currentSearch);
            }

            if (operationVersion == Volatile.Read(ref _operationVersion))
            {
                IsLoading = false;
            }

            currentSearch.Dispose();
        }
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

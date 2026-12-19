using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class ClientsViewModel(IClientService clientService) : ObservableObject
{
    private const string AllTagsOption = "Tous les tags";
    private readonly IClientService _clientService = clientService;
    private CancellationTokenSource? _searchCancellation;
    private IReadOnlyList<Client> _sourceClients = [];

    public ObservableCollection<Client> Clients { get; } = [];
    public ObservableCollection<string> TagOptions { get; } = [AllTagsOption];
    public IReadOnlyList<string> SortOptions { get; } =
        ["Nom (A à Z)", "Plus récemment modifiés", "Moins récemment modifiés"];

    public event EventHandler? AddRequested;
    public event EventHandler<Client>? ClientSelected;
    public event EventHandler? ImportRequested;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoClients))]
    private bool isLoading;

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string? errorMessage;

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string EmptyTitle => !string.IsNullOrWhiteSpace(SearchText)
        ? "Aucun résultat"
        : SelectedTag != AllTagsOption
            ? "Aucun contact pour ce tag"
            : "Votre répertoire commence ici";
    public string EmptyDescription => !string.IsNullOrWhiteSpace(SearchText)
        ? "Essayez un autre nom ou modifiez votre recherche."
        : SelectedTag != AllTagsOption
            ? "Choisissez un autre tag pour afficher des contacts."
            : "Ajoutez un contact pour créer votre première fiche.";

    [ObservableProperty]
    private string selectedTag = AllTagsOption;

    [ObservableProperty]
    private string selectedSortOption = "Nom (A à Z)";

    [ObservableProperty]
    private int filteredCount;

    public bool HasNoClients => !IsLoading && Clients.Count == 0;

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
        _ = SearchAsync();
    }

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnSelectedTagChanged(string value)
    {
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
        ApplyDirectoryView();
    }
    partial void OnSelectedSortOptionChanged(string value) => ApplyDirectoryView();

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
            return;

        try
        {
            ErrorMessage = null;
            await _clientService.DeleteAsync(client.Id);
            _sourceClients = _sourceClients.Where(item => item.Id != client.Id).ToList();
            RefreshTagOptions();
            ApplyDirectoryView();
        }
        catch
        {
            ErrorMessage = "La suppression a échoué. Vérifiez votre connexion locale puis réessayez.";
        }
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsLoading)
            return;

        try
        {
            ErrorMessage = null;
            IsLoading = true;
            _sourceClients = await _clientService.GetAllAsync();
            RefreshTagOptions();
            ApplyDirectoryView();
        }
        catch
        {
            ErrorMessage = "Impossible de charger vos contacts. Réessayez.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RetryAsync()
    {
        if (!string.IsNullOrWhiteSpace(SearchText))
            await SearchAsync();
        else
            await LoadAsync();
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;

        try
        {
            ErrorMessage = null;
            IsLoading = true;
            await Task.Delay(250, cancellationToken);
            var clients = string.IsNullOrWhiteSpace(SearchText)
                ? await _clientService.GetAllAsync(cancellationToken)
                : await _clientService.SearchAsync(SearchText.Trim(), cancellationToken);

            if (cancellationToken.IsCancellationRequested)
                return;

            _sourceClients = clients;
            RefreshTagOptions();
            ApplyDirectoryView();
        }
        catch (OperationCanceledException)
        {
        }
        catch
        {
            if (!cancellationToken.IsCancellationRequested)
                ErrorMessage = "La recherche a échoué. Réessayez.";
        }
        finally
        {
            if (_searchCancellation?.Token == cancellationToken)
                IsLoading = false;
        }
    }

    private void RefreshTagOptions()
    {
        var tags = _sourceClients
            .SelectMany(GetTags)
            .Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(tag => tag, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var currentSelection = SelectedTag;
        TagOptions.Clear();
        TagOptions.Add(AllTagsOption);
        foreach (var tag in tags)
            TagOptions.Add(tag);

        SelectedTag = tags.Contains(currentSelection, StringComparer.CurrentCultureIgnoreCase)
            ? TagOptions.First(tag => string.Equals(tag, currentSelection, StringComparison.CurrentCultureIgnoreCase))
            : AllTagsOption;
    }

    private void ApplyDirectoryView()
    {
        IEnumerable<Client> query = _sourceClients;

        if (!string.IsNullOrWhiteSpace(SelectedTag) && SelectedTag != AllTagsOption)
            query = query.Where(client => GetTags(client).Contains(
                SelectedTag, StringComparer.CurrentCultureIgnoreCase));

        query = SelectedSortOption switch
        {
            "Plus récemment modifiés" => query.OrderByDescending(client => client.UpdatedAt)
                .ThenBy(client => client.FullName, StringComparer.CurrentCultureIgnoreCase),
            "Moins récemment modifiés" => query.OrderBy(client => client.UpdatedAt)
                .ThenBy(client => client.FullName, StringComparer.CurrentCultureIgnoreCase),
            _ => query.OrderBy(client => client.FullName, StringComparer.CurrentCultureIgnoreCase)
        };

        var visibleClients = query.ToList();
        Clients.Clear();
        foreach (var client in visibleClients)
            Clients.Add(client);

        FilteredCount = visibleClients.Count;
        OnPropertyChanged(nameof(HasNoClients));
    }

    private static IReadOnlyList<string> GetTags(Client client)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<string>>(client.TagsJson) ?? [])
                .Where(tag => !string.IsNullOrWhiteSpace(tag))
                .Select(tag => tag.Trim())
                .ToList();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}

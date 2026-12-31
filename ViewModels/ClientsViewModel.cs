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
    private IReadOnlyList<Client> _sourceClients = [];
    private readonly Dictionary<Guid, IReadOnlyList<string>> _tagsByClientId = [];
    private CancellationTokenSource? _searchDebounceCts;
    private bool _hasLoadedSuccessfully;
    private long _directoryInvalidationVersion;

    public ObservableCollection<Client> Clients { get; } = [];
    public ObservableCollection<TagFilterOption> TagOptions { get; } = [new TagFilterOption(AllTagsOption)];
    public IReadOnlyList<string> AvailableTags => TagOptions
        .Where(option => option.Name != AllTagsOption)
        .Select(option => option.Name)
        .ToArray();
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
    public bool HasSelectedTag => SelectedTag != AllTagsOption;
    public bool HasActiveFilters => !string.IsNullOrWhiteSpace(SearchText) ||
        SelectedTag != AllTagsOption || SelectedSortOption != "Nom (A à Z)";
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
        OnPropertyChanged(nameof(HasActiveFilters));
        ScheduleSearch();
    }

    private void ScheduleSearch()
    {
        _searchDebounceCts?.Cancel();
        var cancellation = new CancellationTokenSource();
        _searchDebounceCts = cancellation;
        _ = RunDebouncedSearchAsync(cancellation);
    }

    private async Task RunDebouncedSearchAsync(CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMilliseconds(180), cancellation.Token);
            if (!cancellation.IsCancellationRequested)
            {
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    if (!cancellation.IsCancellationRequested)
                        ApplyDirectoryView();
                });
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // A newer keystroke superseded this search.
        }
        finally
        {
            if (ReferenceEquals(_searchDebounceCts, cancellation))
                _searchDebounceCts = null;
            cancellation.Dispose();
        }
    }

    partial void OnErrorMessageChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnSelectedTagChanged(string value)
    {
        OnPropertyChanged(nameof(EmptyTitle));
        OnPropertyChanged(nameof(EmptyDescription));
        OnPropertyChanged(nameof(HasActiveFilters));
        OnPropertyChanged(nameof(HasSelectedTag));
        RefreshTagSelection();
        ApplyDirectoryView();
    }

    [RelayCommand]
    private void SelectTag(string tag)
    {
        SelectedTag = string.Equals(SelectedTag, tag, StringComparison.CurrentCultureIgnoreCase)
            ? AllTagsOption
            : tag;
    }

    [RelayCommand]
    private void ClearFilters()
    {
        SelectedTag = AllTagsOption;
        SearchText = string.Empty;
        SelectedSortOption = "Nom (A à Z)";
    }
    partial void OnSelectedSortOptionChanged(string value)
    {
        OnPropertyChanged(nameof(HasActiveFilters));
        ApplyDirectoryView();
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
            return;

        try
        {
            ErrorMessage = null;
            await _clientService.DeleteAsync(client.Id);
            _sourceClients = _sourceClients.Where(item => item.Id != client.Id).ToList();
            _tagsByClientId.Remove(client.Id);
            RefreshTagOptions();
            ApplyDirectoryView();
        }
        catch
        {
            ErrorMessage = "La suppression a échoué. Vérifiez votre connexion locale puis réessayez.";
        }
    }

    /// <summary>Marks the cached directory stale after navigating to a workflow that may change contacts.</summary>
    public void InvalidateDirectoryCache()
    {
        Interlocked.Increment(ref _directoryInvalidationVersion);
        _hasLoadedSuccessfully = false;
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (IsLoading || _hasLoadedSuccessfully)
            return;

        try
        {
            ErrorMessage = null;
            IsLoading = true;
            var loadVersion = Volatile.Read(ref _directoryInvalidationVersion);
            _sourceClients = await _clientService.GetDirectoryAsync();
            RebuildTagCache();
            RefreshTagOptions();
            ApplyDirectoryView();
            _hasLoadedSuccessfully = loadVersion == Volatile.Read(ref _directoryInvalidationVersion);
        }
        catch
        {
            _hasLoadedSuccessfully = false;
            ErrorMessage = "Impossible de charger vos contacts. Réessayez.";
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private Task RetryAsync()
    {
        InvalidateDirectoryCache();
        return LoadAsync();
    }

    [RelayCommand]
    private Task SearchAsync()
    {
        // Tous les contacts sont déjà chargés : recherche locale instantanée sur le nom
        // et les tags, sans requête SQLite à chaque caractère.
        ApplyDirectoryView();
        return Task.CompletedTask;
    }

    public async Task UpdateClientTagsAsync(Client client, IReadOnlyList<string> tags, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(tags);

        var normalizedTags = tags
            .Select(tag => tag?.Trim() ?? string.Empty)
            .Where(tag => tag.Length > 0)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        var previousTagsJson = client.TagsJson;
        var previousUpdatedAt = client.UpdatedAt;
        client.TagsJson = JsonSerializer.Serialize(normalizedTags);
        client.UpdatedAt = DateTime.UtcNow;
        try
        {
            var updated = await _clientService.UpdateAsync(client, cancellationToken);
            // Materialize the immutable source snapshot once. The previous code
            // copied the full directory twice for a single tag update.
            var source = _sourceClients.ToList();
            var index = source.FindIndex(item => item.Id == updated.Id);
            if (index >= 0)
            {
                source[index] = updated;
                _sourceClients = source;
            }
            _tagsByClientId[updated.Id] = normalizedTags;
            RefreshTagOptions();
            ApplyDirectoryView();
        }
        catch
        {
            client.TagsJson = previousTagsJson;
            client.UpdatedAt = previousUpdatedAt;
            throw;
        }
    }

    public void SetTagFilter(string? tag)
    {
        SelectedTag = string.IsNullOrWhiteSpace(tag) ? AllTagsOption : tag.Trim();
    }

    public IReadOnlyList<string> GetClientTags(Client client) => GetTags(client);

    private void RebuildTagCache()
    {
        _tagsByClientId.Clear();
        foreach (var client in _sourceClients)
            _tagsByClientId[client.Id] = ParseTags(client.TagsJson);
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
        TagOptions.Add(new TagFilterOption(AllTagsOption));
        foreach (var tag in tags)
            TagOptions.Add(new TagFilterOption(tag));

        SelectedTag = tags.Contains(currentSelection, StringComparer.CurrentCultureIgnoreCase)
            ? tags.First(tag => string.Equals(tag, currentSelection, StringComparison.CurrentCultureIgnoreCase))
            : AllTagsOption;
        RefreshTagSelection();
    }

    private void ApplyDirectoryView()
    {
        IEnumerable<Client> query = _sourceClients;

        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            var term = SearchText.Trim();
            query = query.Where(client =>
                client.FullName.Contains(term, StringComparison.CurrentCultureIgnoreCase) ||
                GetTags(client).Any(tag => tag.Contains(term, StringComparison.CurrentCultureIgnoreCase)));
        }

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

        // Search and tag filtering preserve the current sort order. Remove only
        // contacts that no longer match, then insert newly visible contacts in order.
        // If the requested order genuinely changed (sort selection), rebuild once.
        var targetIds = visibleClients.Select(client => client.Id).ToHashSet();
        var currentIndex = 0;
        var orderStillMatches = true;
        foreach (var client in Clients)
        {
            if (!targetIds.Contains(client.Id))
                continue;
            if (currentIndex >= visibleClients.Count ||
                visibleClients[currentIndex].Id != client.Id)
            {
                orderStillMatches = false;
                break;
            }
            currentIndex++;
        }
        orderStillMatches &= currentIndex == visibleClients.Count;

        if (orderStillMatches)
        {
            for (var index = Clients.Count - 1; index >= 0; index--)
                if (!targetIds.Contains(Clients[index].Id))
                    Clients.RemoveAt(index);

            var existingIds = Clients.Select(client => client.Id).ToHashSet();
            foreach (var client in visibleClients)
                if (existingIds.Add(client.Id))
                    Clients.Add(client);

            for (var index = 0; index < visibleClients.Count; index++)
                if (!ReferenceEquals(Clients[index], visibleClients[index]))
                    Clients[index] = visibleClients[index];
        }
        else
        {
            Clients.Clear();
            foreach (var client in visibleClients)
                Clients.Add(client);
        }

        FilteredCount = visibleClients.Count;
        OnPropertyChanged(nameof(HasNoClients));
    }

    private void RefreshTagSelection()
    {
        foreach (var option in TagOptions)
            option.IsSelected = string.Equals(option.Name, SelectedTag, StringComparison.CurrentCultureIgnoreCase);
    }

    private IReadOnlyList<string> GetTags(Client client) =>
        _tagsByClientId.TryGetValue(client.Id, out var tags)
            ? tags
            : ParseTags(client.TagsJson);

    private static IReadOnlyList<string> ParseTags(string? tagsJson)
    {
        try
        {
            return (JsonSerializer.Deserialize<List<string>>(tagsJson ?? "[]") ?? [])
                .Where(tag => !string.IsNullOrWhiteSpace(tag))
                .Select(tag => tag.Trim())
                .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }
}


public partial class TagFilterOption(string name) : ObservableObject
{
    public string Name { get; } = name;

    [ObservableProperty]
    private bool isSelected;
}

using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaHistoryPage : ContentPage, IQueryAttributable
{
    private readonly AgendaHistoryViewModel _viewModel;
    private Guid _contactId;
    private Guid _loadedContactId;

    public AgendaHistoryPage(AgendaHistoryViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("contactId", out var value) &&
            Guid.TryParse(value?.ToString(), out var contactId))
            _contactId = contactId;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_contactId == Guid.Empty || _loadedContactId == _contactId)
            return;

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            await _viewModel.LoadAsync(_contactId);
            _loadedContactId = _contactId;
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Historique indisponible", exception.Message, "OK");
        }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e)
    {
        _loadedContactId = Guid.Empty;
        await LoadAsync();
    }

    private async void OnConfigureClicked(object? sender, EventArgs e)
    {
        if (_contactId == Guid.Empty)
            return;
        _loadedContactId = Guid.Empty;
        await Shell.Current.GoToAsync($"{nameof(ListDisplayEditorPage)}?contactId={_contactId}");
    }

    private async void OnRecordTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem item })
            return;

        try
        {
            var detailPage = new AgendaHistoryDetailPage(_viewModel, item);
            await Navigation.PushModalAsync(new NavigationPage(detailPage));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

}

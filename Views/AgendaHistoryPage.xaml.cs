using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaHistoryPage : ContentPage, IQueryAttributable
{
    private readonly AgendaHistoryViewModel _viewModel;
    private readonly Func<ClientEditPage> _clientEditPageFactory;
    private Guid _contactId;
    private Guid _loadedContactId;
    private Guid _pendingRecordId;
    private Guid _openedRecordId;

    public AgendaHistoryPage(AgendaHistoryViewModel viewModel, Func<ClientEditPage> clientEditPageFactory)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _clientEditPageFactory = clientEditPageFactory ?? throw new ArgumentNullException(nameof(clientEditPageFactory));
        BindingContext = _viewModel;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue("contactId", out var value) &&
            Guid.TryParse(value?.ToString(), out var contactId))
            _contactId = contactId;

        _pendingRecordId = query.TryGetValue("recordId", out var recordValue) &&
            Guid.TryParse(recordValue?.ToString(), out var recordId)
            ? recordId
            : Guid.Empty;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_contactId == Guid.Empty)
            return;

        if (_loadedContactId != _contactId)
        {
            await LoadAsync();
            if (_loadedContactId != _contactId)
                return;
        }

        await OpenPendingRecordAsync();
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

    private async Task OpenPendingRecordAsync()
    {
        if (_pendingRecordId == Guid.Empty || _pendingRecordId == _openedRecordId)
            return;

        var item = _viewModel.Records.FirstOrDefault(record => record.RecordId == _pendingRecordId);
        if (item is null)
        {
            await DisplayAlertAsync("Rendez-vous introuvable",
                "Ce rendez-vous n’est plus présent dans l’historique affiché.", "OK");
            _pendingRecordId = Guid.Empty;
            return;
        }

        _openedRecordId = item.RecordId;
        await OpenRecordDetailAsync(item);
    }

    private async void OnRecordTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem item })
            return;

        await OpenRecordDetailAsync(item);
    }

    private async Task OpenRecordDetailAsync(AgendaHistoryRecordItem item)
    {
        try
        {
            var detailPage = new AgendaHistoryDetailPage(_viewModel, item, _clientEditPageFactory);
            await Navigation.PushModalAsync(new NavigationPage(detailPage));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

}

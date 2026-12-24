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

    private async void OnSaveDetailsClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem item })
            return;

        try
        {
            await _viewModel.SaveDetailsAsync(item);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnAttachDocumentClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem item })
            return;

        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Joindre un document au rendez-vous"
            });
            if (file is null)
                return;

            await using var stream = await file.OpenReadAsync();
            await _viewModel.AttachDocumentAsync(item, stream, file.FileName, file.ContentType);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Pièce jointe impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenDocumentClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem { HasDocument: true } item })
            return;

        try
        {
            await Launcher.Default.OpenAsync(
                new OpenFileRequest("Ouvrir la pièce jointe", new ReadOnlyFile(item.DocumentPath)));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenUrlClicked(object? sender, EventArgs e)
    {
        if (sender is not BindableObject { BindingContext: AgendaHistoryRecordItem { HasUrl: true } item })
            return;

        try
        {
            await Launcher.Default.OpenAsync(item.Url);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }
}

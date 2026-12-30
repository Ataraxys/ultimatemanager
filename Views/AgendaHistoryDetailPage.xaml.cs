using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaHistoryDetailPage : ContentPage
{
    private readonly AgendaHistoryViewModel _viewModel;
    private AgendaHistoryRecordItem _item;
    private readonly Guid _contactId;

    public AgendaHistoryDetailPage(AgendaHistoryViewModel viewModel, AgendaHistoryRecordItem item, Guid contactId)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _contactId = contactId;
        BindingContext = item;
    }

    private async void OnEditStructureClicked(object? sender, EventArgs e)
    {
        if (_viewModel.RecordTemplateId == Guid.Empty)
            return;

        try
        {
            await Shell.Current.GoToAsync($"{nameof(TemplateEditorPage)}?id={_viewModel.RecordTemplateId}");
            await _viewModel.LoadAsync(_contactId);
            var refreshed = _viewModel.Records.FirstOrDefault(record => record.RecordId == _item.RecordId);
            if (refreshed is not null)
            {
                _item = refreshed;
                BindingContext = _item;
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Modification de la structure impossible", exception.Message, "OK");
        }
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        try
        {
            await _viewModel.SaveDetailsAsync(_item);
            await DisplayAlertAsync("Enregistré", "Les modifications du rendez-vous ont été enregistrées.", "OK");
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private async void OnCloseClicked(object? sender, EventArgs e) =>
        await Shell.Current.Navigation.PopModalAsync();

    private async void OnAttachDocumentClicked(object? sender, EventArgs e)
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Joindre un document au rendez-vous"
            });
            if (file is null) return;

            await using var stream = await file.OpenReadAsync();
            await _viewModel.AttachDocumentAsync(_item, stream, file.FileName, file.ContentType);
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Pièce jointe impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenDocumentClicked(object? sender, EventArgs e)
    {
        if (!_item.HasDocument) return;
        try
        {
            await Launcher.Default.OpenAsync(
                new OpenFileRequest("Ouvrir la pièce jointe", new ReadOnlyFile(_item.DocumentPath)));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK");
        }
    }

    private async void OnOpenUrlClicked(object? sender, EventArgs e)
    {
        if (!_item.HasUrl) return;
        try { await Launcher.Default.OpenAsync(_item.Url); }
        catch (Exception exception) { await DisplayAlertAsync("Ouverture impossible", exception.Message, "OK"); }
    }
}
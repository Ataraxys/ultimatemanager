using Microsoft.Extensions.DependencyInjection;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaHistoryDetailPage : ContentPage
{
    private readonly AgendaHistoryViewModel _viewModel;
    private readonly AgendaHistoryRecordItem _item;
    private readonly IServiceProvider _services;

    public AgendaHistoryDetailPage(
        AgendaHistoryViewModel viewModel,
        AgendaHistoryRecordItem item,
        IServiceProvider services)
    {
        InitializeComponent();
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _item = item ?? throw new ArgumentNullException(nameof(item));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        BindingContext = item;
    }

    private async void OnEditStructureClicked(object? sender, EventArgs e)
    {
        if (_viewModel.RecordTemplateId == Guid.Empty)
            return;

        try
        {
            // Keep the appointment detail and history alive; push the editor onto
            // the NavigationPage that already hosts this modal detail screen.
            var editorPage = _services.GetRequiredService<TemplateEditorPage>();
            await editorPage.LoadTemplateAsync(_viewModel.RecordTemplateId);
            await Navigation.PushAsync(editorPage);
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
        await Navigation.PopModalAsync();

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
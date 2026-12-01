using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class MeetingEditorPage : ContentPage
{
    private readonly MeetingEditorViewModel _viewModel;

    public MeetingEditorPage(MeetingEditorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (await _viewModel.SaveAsync())
            await Navigation.PopModalAsync();
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Supprimer le rendez-vous", "Cette action est définitive.", "Supprimer", "Annuler"))
            return;
        try
        {
            await _viewModel.DeleteAsync();
            await Navigation.PopModalAsync();
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Suppression impossible", exception.Message, "OK");
        }
    }

    private async void OnCancelClicked(object? sender, EventArgs e) =>
        await Navigation.PopModalAsync();
}

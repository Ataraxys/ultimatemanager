using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class MeetingEditorPage : ContentPage
{
    private readonly MeetingEditorViewModel _viewModel;
    private readonly Func<Task>? _onChanged;

    public MeetingEditorPage(MeetingEditorViewModel viewModel, Func<Task>? onChanged = null)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _onChanged = onChanged;
        BindingContext = viewModel;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        if (await _viewModel.SaveAsync())
        {
            if (_onChanged is not null) await _onChanged();
            await Navigation.PopModalAsync();
        }
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Supprimer le rendez-vous", "Cette action est définitive.", "Supprimer", "Annuler"))
            return;
        try
        {
            await _viewModel.DeleteAsync();
            if (_onChanged is not null) await _onChanged();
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

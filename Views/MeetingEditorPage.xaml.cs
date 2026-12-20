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
        try
        {
            var conflicts = await _viewModel.GetConflictsAsync();
            if (conflicts.Count > 0)
            {
                var details = string.Join("\n", conflicts.Take(4).Select(item => $"• {item.Title} — {item.DateDisplay} ({item.TimeDisplay})"));
                var message = $"Ce rendez-vous chevauche {conflicts.Count} autre(s) rendez-vous :\n{details}\n\nSouhaitez-vous l’enregistrer quand même ?";
                if (!await DisplayAlertAsync("Conflit d’agenda", message, "Enregistrer quand même", "Modifier"))
                    return;
            }

            if (await _viewModel.SaveAsync())
            {
                if (!string.IsNullOrWhiteSpace(_viewModel.ErrorMessage))
                    await DisplayAlertAsync("Rendez-vous enregistré", _viewModel.ErrorMessage, "OK");
                if (_onChanged is not null)
                {
                    try { await _onChanged(); }
                    catch (Exception refreshException)
                    {
                        await DisplayAlertAsync("Rendez-vous enregistré", $"L’actualisation de l’affichage a échoué : {refreshException.Message}", "OK");
                    }
                }
                await Navigation.PopModalAsync();
            }
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Enregistrement impossible", exception.Message, "OK");
        }
    }

    private void OnClearContactClicked(object? sender, EventArgs e) =>
        _viewModel.SelectedContact = null;

    private async void OnOpenLocationClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_viewModel.Location)) return;
        var point = _viewModel.MeetingAddress?.Location;
        var query = point is not null
            ? $"{point.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{point.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            : _viewModel.Location;
        var url = $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(query)}";
        try { await Launcher.Default.OpenAsync(url); }
        catch (Exception exception) { await DisplayAlertAsync("Ouverture de la carte impossible", exception.Message, "OK"); }
    }

    private async void OnPickLocationClicked(object? sender, EventArgs e)
    {
        try { await _viewModel.PickAddressOnMapAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Sélection GPS impossible", exception.Message, "OK"); }
    }

    private async void OnDeleteClicked(object? sender, EventArgs e)
    {
        if (!await DisplayAlertAsync("Supprimer le rendez-vous", "Cette action est définitive.", "Supprimer", "Annuler"))
            return;
        try
        {
            await _viewModel.DeleteAsync();
            if (!string.IsNullOrWhiteSpace(_viewModel.ErrorMessage))
                await DisplayAlertAsync("Rendez-vous supprimé", _viewModel.ErrorMessage, "OK");
            if (_onChanged is not null)
            {
                try { await _onChanged(); }
                catch (Exception refreshException)
                {
                    await DisplayAlertAsync("Rendez-vous supprimé", $"L’actualisation de l’affichage a échoué : {refreshException.Message}", "OK");
                }
            }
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

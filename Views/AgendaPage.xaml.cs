using Microsoft.Extensions.DependencyInjection;
using UltimateManager.Models;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaPage : ContentPage
{
    private readonly AgendaViewModel _viewModel;

    public AgendaPage(AgendaViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshAgendaAsync();
    }

    private async void OnPreviousDayClicked(object? sender, EventArgs e) =>
        await MoveDayAsync(-1);

    private async void OnNextDayClicked(object? sender, EventArgs e) =>
        await MoveDayAsync(1);

    private async void OnTodayClicked(object? sender, EventArgs e)
    {
        try { await _viewModel.GoToTodayAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnViewModeChanged(object? sender, EventArgs e) =>
        await RefreshAgendaAsync();

    private async void OnDateSelected(object? sender, DateChangedEventArgs e)
    {
        if (e.NewDate is DateTime newDate)
            _viewModel.SelectedDate = newDate;

        await RefreshAgendaAsync();
    }

    private async Task RefreshAgendaAsync()
    {
        try { await _viewModel.LoadAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task MoveDayAsync(int offset)
    {
        try { await _viewModel.MoveDayAsync(offset); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) =>
        await OpenMeetingEditorAsync(null, null);

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id, null);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId, Guid? contactId)
    {
        try
        {
            var viewModel = App.Services.GetRequiredService<MeetingEditorViewModel>();
            var page = new MeetingEditorPage(viewModel, () => RefreshAgendaAsync());
            await viewModel.LoadAsync(meetingId, contactId);
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK");
        }
    }
}

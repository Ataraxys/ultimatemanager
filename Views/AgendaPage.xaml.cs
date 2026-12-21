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

    private async void OnPreviousMonthClicked(object? sender, EventArgs e) =>
        await MoveMonthAsync(-1);

    private async void OnNextMonthClicked(object? sender, EventArgs e) =>
        await MoveMonthAsync(1);

    private async void OnTodayClicked(object? sender, EventArgs e)
    {
        try { await _viewModel.GoToTodayAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnCalendarDayTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: CalendarDayItem day })
            await SelectDateAsync(day.Date);
    }

    private async Task RefreshAgendaAsync()
    {
        try { await _viewModel.LoadAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task MoveMonthAsync(int offset)
    {
        try { await _viewModel.MoveDayAsync(offset); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task SelectDateAsync(DateTime date)
    {
        try { await _viewModel.SelectDateAsync(date); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) =>
        await OpenMeetingEditorAsync(null);

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId)
    {
        try
        {
            var viewModel = App.Services.GetRequiredService<MeetingEditorViewModel>();
            var page = new MeetingEditorPage(viewModel, () => RefreshAgendaAsync());
            await viewModel.LoadAsync(meetingId, null);
            if (meetingId is null)
                viewModel.MeetingDate = _viewModel.SelectedDate.Date;
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK");
        }
    }
    private async void OnOpenMeetingMapClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: Meeting meeting }) return;
        var point = meeting.MeetingAddress?.Location;
        if (point is null && string.IsNullOrWhiteSpace(meeting.MeetingAddress?.Address) && string.IsNullOrWhiteSpace(meeting.Location)) return;
        var query = point is not null
            ? $"{point.Latitude.ToString(System.Globalization.CultureInfo.InvariantCulture)},{point.Longitude.ToString(System.Globalization.CultureInfo.InvariantCulture)}"
            : (string.IsNullOrWhiteSpace(meeting.MeetingAddress?.Address) ? meeting.Location : meeting.MeetingAddress.Address);
        var url = $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(query)}";
        try { await Launcher.Default.OpenAsync(url); }
        catch (Exception exception) { await DisplayAlertAsync("Ouverture de Google Maps impossible", exception.Message, "OK"); }
    }
}

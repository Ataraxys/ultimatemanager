using Microsoft.Extensions.DependencyInjection;
using UltimateManager.Models;
using UltimateManager.ViewModels;

namespace UltimateManager.Views;

public partial class AgendaPage : ContentPage
{
    private readonly AgendaViewModel _viewModel;
    private readonly IServiceProvider _services;

    public AgendaPage(AgendaViewModel viewModel, IServiceProvider services)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _services = services;
        BindingContext = viewModel;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await RefreshAgendaAsync();
    }

    private async void OnPreviousMonthClicked(object? sender, EventArgs e) => await MoveMonthAsync(-1);
    private async void OnNextMonthClicked(object? sender, EventArgs e) => await MoveMonthAsync(1);

    private async void OnTodayClicked(object? sender, EventArgs e)
    {
        try { await _viewModel.GoToTodayAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnCalendarDayTapped(object? sender, TappedEventArgs e)
    {
        if (sender is BindableObject { BindingContext: CalendarDayItem day })
        {
            try { await _viewModel.SelectDateAsync(day.Date); }
            catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
        }
    }

    private async Task RefreshAgendaAsync()
    {
        try { await _viewModel.LoadAsync(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task MoveMonthAsync(int offset)
    {
        try { await _viewModel.MoveMonthAsync(offset); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) => await OpenMeetingEditorAsync(null);

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId)
    {
        try
        {
            var viewModel = _services.GetRequiredService<MeetingEditorViewModel>();
            var page = new MeetingEditorPage(viewModel, () => RefreshAgendaAsync());
            await viewModel.LoadAsync(meetingId);
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }
}

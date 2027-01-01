using UltimateManager.Models;
using UltimateManager.ViewModels;
using UltimateManager.Services;

namespace UltimateManager.Views;

public partial class AgendaPage : ContentPage
{
    private readonly AgendaViewModel _viewModel;
    private readonly MeetingEditorPageFactory _meetingEditorPageFactory;
    private readonly IMeetingService _meetingService;

    public AgendaPage(AgendaViewModel viewModel, MeetingEditorPageFactory meetingEditorPageFactory, IMeetingService meetingService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _meetingEditorPageFactory = meetingEditorPageFactory;
        _meetingService = meetingService;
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
        try { await _viewModel.RefreshAsync(); ScrollDateIntoView(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task MoveMonthAsync(int offset)
    {
        try { await _viewModel.MoveDayAsync(offset); ScrollDateIntoView(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private async Task SelectDateAsync(DateTime date)
    {
        try { await _viewModel.SelectDateAsync(date); ScrollDateIntoView(); }
        catch (Exception exception) { await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK"); }
    }

    private void ScrollDateIntoView()
    {
        var selected = _viewModel.MonthDays.FirstOrDefault(day => day.Date.Date == _viewModel.SelectedDate.Date);
        if (selected is not null)
            AgendaDateStrip.ScrollTo(selected, ScrollToPosition.Center, animate: false);
    }

    private async void OnAddMeetingClicked(object? sender, EventArgs e) =>
        await OpenMeetingEditorAsync(null);

    private async void OnMeetingClicked(object? sender, EventArgs e)
    {
        if (sender is Button { BindingContext: Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async void OnMeetingTapped(object? sender, TappedEventArgs e)
    {
        if (sender is Border { BindingContext: Meeting meeting })
            await OpenMeetingEditorAsync(meeting.Id);
    }

    private async Task OpenMeetingEditorAsync(Guid? meetingId)
    {
        try
        {
            var page = await _meetingEditorPageFactory.CreateAsync(
                meetingId,
                contactId: null,
                initialDate: meetingId is null ? _viewModel.SelectedDate.Date : null,
                onChanged: RefreshAgendaAsync);
            await Navigation.PushModalAsync(new NavigationPage(page));
        }
        catch (Exception exception)
        {
            await DisplayAlertAsync("Agenda indisponible", exception.Message, "OK");
        }
    }

    private async void OnMeetingOptionsClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { BindingContext: Meeting meeting }) return;

        var action = await DisplayActionSheetAsync(
            meeting.Title,
            "Annuler",
            null,
            "Déplacer / modifier",
            "Copier le rendez-vous",
            "Supprimer le rendez-vous");

        if (action == "Déplacer / modifier")
        {
            await OpenMeetingEditorAsync(meeting.Id);
            return;
        }

        if (action == "Supprimer le rendez-vous")
        {
            if (!await DisplayAlertAsync(
                    "Supprimer le rendez-vous",
                    $"Supprimer « {meeting.Title} » ? Cette action est définitive.",
                    "Supprimer",
                    "Annuler"))
                return;

            try
            {
                await _meetingService.DeleteAsync(meeting.Id);
                await RefreshAgendaAsync();
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Suppression impossible", exception.Message, "OK");
            }

            return;
        }

        if (action == "Copier le rendez-vous")
        {
            try
            {
                var source = await _meetingService.GetByIdAsync(meeting.Id);
                if (source is null)
                {
                    await DisplayAlertAsync("Copie impossible", "Ce rendez-vous n’existe plus.", "OK");
                    return;
                }

                var now = DateTime.UtcNow;
                await _meetingService.SaveAsync(new Meeting
                {
                    Id = Guid.NewGuid(),
                    WorkspaceId = source.WorkspaceId,
                    ContactId = source.ContactId,
                    StartAt = source.StartAt,
                    EndAt = source.EndAt,
                    Title = string.IsNullOrWhiteSpace(source.Title) ? "Copie du rendez-vous" : $"{source.Title} (copie)",
                    IsAllDay = source.IsAllDay,
                    ReminderEnabled = source.ReminderEnabled,
                    ReminderMinutesBefore = source.ReminderMinutesBefore,
                    MeetingAddress = source.MeetingAddress,
                    Location = source.Location,
                    Notes = source.Notes,
                    Status = UltimateManager.Domain.Enums.MeetingStatus.Planned,
                    CreatedAt = now,
                    UpdatedAt = now
                });

                await RefreshAgendaAsync();
                await DisplayAlertAsync("Rendez-vous copié", "La copie a été créée au même créneau. Vous pouvez ensuite la déplacer ou la modifier.", "OK");
            }
            catch (Exception exception)
            {
                await DisplayAlertAsync("Copie impossible", exception.Message, "OK");
            }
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

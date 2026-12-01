using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public partial class AgendaViewModel(
    IMeetingService meetingService,
    IClientService clientService) : ObservableObject
{
    private readonly IMeetingService _meetingService = meetingService;
    private readonly IClientService _clientService = clientService;
    private IReadOnlyList<Meeting> _monthMeetings = [];
    private DateTime _calendarStart;

    public ObservableCollection<Meeting> Meetings { get; } = [];
    public ObservableCollection<CalendarDayItem> CalendarDays { get; } = [];

    [ObservableProperty] private DateTime selectedDate = DateTime.Today;
    [ObservableProperty] private bool isLoading;
    [ObservableProperty] private string daySummary = string.Empty;
    [ObservableProperty] private string monthTitle = string.Empty;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading) return;
        try
        {
            IsLoading = true;
            var firstOfMonth = new DateTime(SelectedDate.Year, SelectedDate.Month, 1);
            _calendarStart = GetWeekStart(firstOfMonth);
            var calendarEnd = _calendarStart.AddDays(42);
            var meetings = await _meetingService.GetBetweenAsync(_calendarStart, calendarEnd, cancellationToken);
            var contacts = await _clientService.GetAllAsync(cancellationToken);
            var names = contacts.ToDictionary(contact => contact.Id, contact => contact.FullName);
            foreach (var meeting in meetings)
                meeting.ContactName = meeting.ContactId is Guid id && names.TryGetValue(id, out var name) ? name : string.Empty;

            _monthMeetings = meetings;
            MonthTitle = firstOfMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
            RebuildCalendar();
            UpdateSelectedDayMeetings();
        }
        finally { IsLoading = false; }
    }

    public async Task MoveMonthAsync(int offset, CancellationToken cancellationToken = default)
    {
        SelectedDate = SelectedDate.AddMonths(offset);
        await LoadAsync(cancellationToken);
    }

    public async Task SelectDateAsync(DateTime date, CancellationToken cancellationToken = default)
    {
        var normalized = date.Date;
        var monthChanged = normalized.Year != SelectedDate.Year || normalized.Month != SelectedDate.Month;
        SelectedDate = normalized;
        if (monthChanged || CalendarDays.Count == 0)
        {
            await LoadAsync(cancellationToken);
            return;
        }
        RebuildCalendar();
        UpdateSelectedDayMeetings();
    }

    public async Task GoToTodayAsync(CancellationToken cancellationToken = default)
    {
        SelectedDate = DateTime.Today;
        await LoadAsync(cancellationToken);
    }

    private void RebuildCalendar()
    {
        CalendarDays.Clear();
        for (var index = 0; index < 42; index++)
        {
            var date = _calendarStart.AddDays(index);
            var hasMeetings = _monthMeetings.Any(meeting =>
                meeting.Status != MeetingStatus.Cancelled &&
                meeting.StartAt < date.AddDays(1) && meeting.EndAt > date);
            CalendarDays.Add(new CalendarDayItem(date, date.Month == SelectedDate.Month,
                date.Date == SelectedDate.Date, hasMeetings));
        }
    }

    private void UpdateSelectedDayMeetings()
    {
        Meetings.Clear();
        var dayStart = SelectedDate.Date;
        var dayEnd = dayStart.AddDays(1);
        foreach (var meeting in _monthMeetings.Where(item => item.StartAt < dayEnd && item.EndAt > dayStart)
                     .OrderBy(item => item.StartAt))
            Meetings.Add(meeting);

        var countLabel = Meetings.Count switch
        {
            0 => "aucun rendez-vous",
            1 => "1 rendez-vous",
            _ => $"{Meetings.Count} rendez-vous"
        };
        DaySummary = $"{SelectedDate.ToString("dddd d MMMM", CultureInfo.CurrentCulture)} · {countLabel}";
    }

    private static DateTime GetWeekStart(DateTime date) =>
        date.AddDays(-(((int)date.DayOfWeek + 6) % 7));
}

public sealed record CalendarDayItem(DateTime Date, bool IsCurrentMonth, bool IsSelected, bool HasMeetings)
{
    public string DayNumber => Date.Day.ToString(CultureInfo.InvariantCulture);
    public Color BackgroundColor => IsSelected ? Color.FromArgb("#176B57") : Colors.Transparent;
    public Color TextColor => IsSelected ? Colors.White :
        IsCurrentMonth ? Color.FromArgb("#24312C") : Color.FromArgb("#A3ADA8");
    public Color MarkerColor => IsSelected ? Colors.White : Color.FromArgb("#176B57");
}

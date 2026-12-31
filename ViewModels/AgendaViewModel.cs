using System.Collections.ObjectModel;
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
    private readonly SemaphoreSlim _loadGate = new(1, 1);
    private IReadOnlyList<Meeting> _monthMeetings = [];
    private DateTime? _loadedMonthStart;

    public ObservableCollection<Meeting> Meetings { get; } = [];
    public ObservableCollection<CalendarDayItem> MonthDays { get; } = [];

    [ObservableProperty]
    private DateTime selectedDate = DateTime.Today;

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string daySummary = string.Empty;

    [ObservableProperty]
    private string monthTitle = string.Empty;

    public Task RefreshAsync(CancellationToken cancellationToken = default) =>
        LoadCoreAsync(cancellationToken, forceRefresh: true);

    public Task LoadAsync(CancellationToken cancellationToken = default) =>
        LoadCoreAsync(cancellationToken, forceRefresh: false);

    private async Task LoadCoreAsync(CancellationToken cancellationToken, bool forceRefresh)
    {
        await _loadGate.WaitAsync(cancellationToken);
        try
        {
            if (forceRefresh)
                _loadedMonthStart = null;

            var selectedDay = SelectedDate.Date;
            var monthStart = new DateTime(selectedDay.Year, selectedDay.Month, 1);

            if (_loadedMonthStart != monthStart)
            {
                IsLoading = true;
                var monthEnd = monthStart.AddMonths(1);
                var meetings = await _meetingService.GetBetweenAsync(monthStart, monthEnd, cancellationToken);
                var contactIds = meetings
                    .Where(meeting => meeting.ContactId.HasValue)
                    .Select(meeting => meeting.ContactId!.Value)
                    .Distinct()
                    .ToArray();
                var contacts = await _clientService.GetByIdsAsync(contactIds, cancellationToken);
                var names = contacts.ToDictionary(contact => contact.Id, contact => contact.FullName);

                _monthMeetings = meetings
                    .OrderBy(meeting => meeting.StartAt)
                    .Select(meeting =>
                    {
                        meeting.ContactName = meeting.ContactId is Guid id && names.TryGetValue(id, out var name)
                            ? name
                            : string.Empty;
                        return meeting;
                    })
                    .ToList();

                MonthTitle = monthStart.ToString("MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture);
                _loadedMonthStart = monthStart;
            }

            // Changing the selected day inside an already loaded month is an in-memory
            // operation: no SQLite reads and no contact-directory reload are required.
            UpdateSelectedDay(selectedDay);
        }
        finally
        {
            IsLoading = false;
            _loadGate.Release();
        }
    }

    private void UpdateSelectedDay(DateTime selectedDay)
    {
        Meetings.Clear();
        foreach (var meeting in _monthMeetings.Where(meeting => meeting.StartAt.Date == selectedDay))
            Meetings.Add(meeting);

        BuildMonthDays(selectedDay);

        var countLabel = Meetings.Count switch
        {
            0 => "aucun rendez-vous",
            1 => "1 rendez-vous",
            _ => $"{Meetings.Count} rendez-vous"
        };
        DaySummary = $"{selectedDay.ToString("dddd d MMMM", System.Globalization.CultureInfo.CurrentCulture)} · {countLabel}";
    }

    private void BuildMonthDays(DateTime selectedDay)
    {
        MonthDays.Clear();
        var monthStart = new DateTime(selectedDay.Year, selectedDay.Month, 1);
        var counts = _monthMeetings.GroupBy(meeting => meeting.StartAt.Date)
            .ToDictionary(group => group.Key, group => group.Count());

        // Render a complete Monday-first month grid. Adjacent-month dates fill the
        // first and last weeks so weekday columns remain stable from month to month.
        var leadingDays = ((int)monthStart.DayOfWeek + 6) % 7;
        var gridStart = monthStart.AddDays(-leadingDays);
        var dayCount = DateTime.DaysInMonth(selectedDay.Year, selectedDay.Month);
        var cellCount = ((leadingDays + dayCount + 6) / 7) * 7;

        for (var offset = 0; offset < cellCount; offset++)
        {
            var date = gridStart.AddDays(offset);
            var count = counts.GetValueOrDefault(date.Date);
            MonthDays.Add(new CalendarDayItem
            {
                Date = date,
                DayLabel = date.ToString("ddd", System.Globalization.CultureInfo.CurrentCulture),
                DayNumber = date.Day.ToString(),
                MeetingCountText = count == 0 ? string.Empty : count.ToString(),
                HasMeetings = count > 0,
                IsSelected = date.Date == selectedDay.Date,
                IsCurrentMonth = date.Month == selectedDay.Month && date.Year == selectedDay.Year,
                IsToday = date.Date == DateTime.Today
            });
        }
    }

    public async Task SelectDateAsync(DateTime date, CancellationToken cancellationToken = default)
    {
        SelectedDate = date.Date;
        await LoadAsync(cancellationToken);
    }

    public async Task MoveDayAsync(int monthOffset, CancellationToken cancellationToken = default)
    {
        SelectedDate = SelectedDate.AddMonths(monthOffset);
        await LoadAsync(cancellationToken);
    }

    public async Task GoToTodayAsync(CancellationToken cancellationToken = default)
    {
        SelectedDate = DateTime.Today;
        await LoadAsync(cancellationToken);
    }
}

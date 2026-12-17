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

    public ObservableCollection<Meeting> Meetings { get; } = [];
    public IReadOnlyList<string> ViewModes { get; } = ["Jour", "Semaine", "Mois"];

    [ObservableProperty]
    private DateTime selectedDate = DateTime.Today;

    [ObservableProperty]
    private string selectedViewMode = "Jour";

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private string daySummary = string.Empty;

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        if (IsLoading) return;
        try
        {
            IsLoading = true;
            var day = SelectedDate.Date;
            var (rangeStart, rangeEnd) = SelectedViewMode switch
            {
                "Semaine" => GetWeekRange(day),
                "Mois" => GetMonthRange(day),
                _ => (day, day.AddDays(1))
            };
            var meetings = await _meetingService.GetBetweenAsync(rangeStart, rangeEnd, cancellationToken);
            var contacts = await _clientService.GetAllAsync(cancellationToken);
            var names = contacts.ToDictionary(contact => contact.Id, contact => contact.FullName);
            Meetings.Clear();
            foreach (var meeting in meetings)
            {
                meeting.ContactName = meeting.ContactId is Guid id && names.TryGetValue(id, out var name)
                    ? name
                    : string.Empty;
                Meetings.Add(meeting);
            }

            var countLabel = Meetings.Count switch
            {
                0 => "aucun rendez-vous",
                1 => "1 rendez-vous",
                _ => $"{Meetings.Count} rendez-vous"
            };
            DaySummary = SelectedViewMode switch
            {
                "Semaine" => $"Semaine du {rangeStart:dd/MM/yyyy} · {countLabel}",
                "Mois" => $"{rangeStart.ToString("MMMM yyyy", System.Globalization.CultureInfo.CurrentCulture)} · {countLabel}",
                _ => countLabel
            };
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task MoveDayAsync(int offset, CancellationToken cancellationToken = default)
    {
        SelectedDate = SelectedViewMode switch
        {
            "Semaine" => SelectedDate.AddDays(offset * 7),
            "Mois" => SelectedDate.AddMonths(offset),
            _ => SelectedDate.AddDays(offset)
        };
        await LoadAsync(cancellationToken);
    }

    private static (DateTime Start, DateTime End) GetWeekRange(DateTime day)
    {
        var daysSinceMonday = ((int)day.DayOfWeek + 6) % 7;
        var start = day.AddDays(-daysSinceMonday);
        return (start, start.AddDays(7));
    }

    private static (DateTime Start, DateTime End) GetMonthRange(DateTime day)
    {
        var start = new DateTime(day.Year, day.Month, 1);
        return (start, start.AddMonths(1));
    }

    public async Task GoToTodayAsync(CancellationToken cancellationToken = default)
    {
        SelectedDate = DateTime.Today;
        await LoadAsync(cancellationToken);
    }
}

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

    [ObservableProperty]
    private DateTime selectedDate = DateTime.Today;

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
            var meetings = await _meetingService.GetBetweenAsync(day, day.AddDays(1), cancellationToken);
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

            DaySummary = Meetings.Count switch
            {
                0 => "Aucun rendez-vous prévu",
                1 => "1 rendez-vous",
                _ => $"{Meetings.Count} rendez-vous"
            };
        }
        finally
        {
            IsLoading = false;
        }
    }

    public async Task MoveDayAsync(int offset, CancellationToken cancellationToken = default)
    {
        SelectedDate = SelectedDate.AddDays(offset);
        await LoadAsync(cancellationToken);
    }

    public async Task GoToTodayAsync(CancellationToken cancellationToken = default)
    {
        SelectedDate = DateTime.Today;
        await LoadAsync(cancellationToken);
    }
}

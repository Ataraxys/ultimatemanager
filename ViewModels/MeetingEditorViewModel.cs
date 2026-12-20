using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

public sealed record MeetingReminderOption(int Minutes, string Label);

public partial class MeetingEditorViewModel(
    IMeetingService meetingService,
    IClientService clientService,
    IAutomaticBackupService backupService,
    IMeetingReminderService reminderService) : ObservableObject
{
    private readonly IMeetingService _meetingService = meetingService;
    private readonly IClientService _clientService = clientService;
    private readonly IAutomaticBackupService _backupService = backupService;
    private readonly IMeetingReminderService _reminderService = reminderService;
    private Guid _meetingId;
    private DateTime _createdAt;

    public ObservableCollection<Client> Contacts { get; } = [];
    public IReadOnlyList<string> StatusOptions { get; } = ["Prévu", "Terminé", "Annulé"];
    public IReadOnlyList<MeetingReminderOption> ReminderOptions { get; } =
    [
        new(5, "5 minutes avant"),
        new(10, "10 minutes avant"),
        new(15, "15 minutes avant"),
        new(30, "30 minutes avant"),
        new(60, "1 heure avant"),
        new(1440, "24 heures avant")
    ];

    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private DateTime meetingDate = DateTime.Today;
    [ObservableProperty] private TimeSpan startTime = new(9, 0, 0);
    [ObservableProperty] private TimeSpan endTime = new(10, 0, 0);
    [ObservableProperty] private bool isAllDay;
    [ObservableProperty] private bool isReminderEnabled;
    [ObservableProperty] private MeetingReminderOption? selectedReminderOption;
    [ObservableProperty] private string location = string.Empty;
    [ObservableProperty] private string notes = string.Empty;
    [ObservableProperty] private Client? selectedContact;
    public bool HasSelectedContact => SelectedContact is not null;
    partial void OnSelectedReminderOptionChanged(MeetingReminderOption? value)
    {
        if (value is not null)
            ReminderMinutesBefore = value.Minutes;
    }
    public int ReminderMinutesBefore { get; private set; } = 15;
    partial void OnSelectedContactChanged(Client? value) => OnPropertyChanged(nameof(HasSelectedContact));
    [ObservableProperty] private string statusLabel = "Prévu";

    public MeetingStatus Status
    {
        get => StatusLabel switch
        {
            "Terminé" => MeetingStatus.Completed,
            "Annulé" => MeetingStatus.Cancelled,
            _ => MeetingStatus.Planned
        };
        set => StatusLabel = value switch
        {
            MeetingStatus.Completed => "Terminé",
            MeetingStatus.Cancelled => "Annulé",
            _ => "Prévu"
        };
    }
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private bool isExistingMeeting;

    public async Task LoadAsync(Guid? meetingId = null, Guid? contactId = null, CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            Contacts.Clear();
            foreach (var contact in (await _clientService.GetAllAsync(cancellationToken)).OrderBy(item => item.FullName))
                Contacts.Add(contact);

            Meeting meeting;
            if (meetingId is Guid id && id != Guid.Empty)
            {
                meeting = await _meetingService.GetByIdAsync(id, cancellationToken)
                    ?? throw new InvalidOperationException("Ce rendez-vous n’existe plus.");
                IsExistingMeeting = true;
            }
            else
            {
                var now = DateTime.Now;
                var roundedMinutes = ((now.Minute + 29) / 30) * 30;
                var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddMinutes(roundedMinutes);
                if (start.Date > now.Date) start = now.Date.AddDays(1).AddHours(9);
                meeting = new Meeting
                {
                    Id = Guid.Empty,
                    StartAt = start,
                    EndAt = start.AddHours(1),
                    ContactId = contactId
                };
                IsExistingMeeting = false;
            }

            _meetingId = meeting.Id;
            _createdAt = meeting.CreatedAt;
            Title = meeting.Title;
            MeetingDate = meeting.StartAt.Date;
            StartTime = meeting.StartAt.TimeOfDay;
            EndTime = meeting.EndAt.TimeOfDay;
            IsAllDay = meeting.IsAllDay;
            IsReminderEnabled = meeting.ReminderEnabled;
            ReminderMinutesBefore = meeting.ReminderMinutesBefore;
            SelectedReminderOption = ReminderOptions.FirstOrDefault(option => option.Minutes == ReminderMinutesBefore)
                ?? ReminderOptions.First(option => option.Minutes == 15);
            Location = meeting.Location;
            Notes = meeting.Notes;
            Status = meeting.Status;
            SelectedContact = meeting.ContactId is Guid selectedId
                ? Contacts.FirstOrDefault(contact => contact.Id == selectedId)
                : null;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public Task<IReadOnlyList<Meeting>> GetConflictsAsync(CancellationToken cancellationToken = default)
    {
        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : StartTime);
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(EndTime);
        if (Status == MeetingStatus.Cancelled || end <= start)
            return Task.FromResult<IReadOnlyList<Meeting>>([]);
        return _meetingService.GetConflictsAsync(
            start,
            end,
            _meetingId == Guid.Empty ? null : _meetingId,
            cancellationToken);
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ErrorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(Title))
        {
            ErrorMessage = "Le titre du rendez-vous est obligatoire.";
            return false;
        }

        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : StartTime);
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(EndTime);
        if (!IsAllDay && end <= start)
        {
            ErrorMessage = "L’heure de fin doit être postérieure à l’heure de début.";
            return false;
        }

        try
        {
            IsBusy = true;
            var meeting = await _meetingService.SaveAsync(new Meeting
            {
                Id = _meetingId,
                CreatedAt = _createdAt,
                Title = Title.Trim(),
                StartAt = start,
                EndAt = end,
                IsAllDay = IsAllDay,
                ReminderEnabled = IsReminderEnabled,
                ReminderMinutesBefore = ReminderMinutesBefore,
                Location = Location,
                Notes = Notes,
                ContactId = SelectedContact?.Id,
                Status = Status
            }, cancellationToken);
            _meetingId = meeting.Id;
            IsExistingMeeting = true;
            try
            {
                var reminderScheduled = await _reminderService.ScheduleAsync(meeting, cancellationToken);
                if (!reminderScheduled)
                    ErrorMessage = "Le rendez-vous est enregistré, mais les notifications sont désactivées sur cet appareil.";
            }
            catch (Exception reminderException)
            {
                ErrorMessage = $"Le rendez-vous est enregistré, mais le rappel n’a pas pu être programmé : {reminderException.Message}";
            }
            try
            {
                await _backupService.SaveAfterChangeAsync(cancellationToken);
            }
            catch (Exception backupException)
            {
                ErrorMessage = string.IsNullOrWhiteSpace(ErrorMessage)
                    ? $"Le rendez-vous est enregistré, mais la sauvegarde automatique a échoué : {backupException.Message}"
                    : $"{ErrorMessage} La sauvegarde automatique a également échoué : {backupException.Message}";
            }
            return true;
        }
        catch (Exception exception)
        {
            ErrorMessage = exception.Message;
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        if (_meetingId == Guid.Empty) return;
        ErrorMessage = string.Empty;
        await _meetingService.DeleteAsync(_meetingId, cancellationToken);
        await _reminderService.CancelAsync(_meetingId);
        try
        {
            await _backupService.SaveAfterChangeAsync(cancellationToken);
        }
        catch (Exception backupException)
        {
            ErrorMessage = $"Le rendez-vous est supprimé, mais la sauvegarde automatique a échoué : {backupException.Message}";
        }
    }
}

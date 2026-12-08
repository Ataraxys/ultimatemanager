using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UltimateManager.Models;
using UltimateManager.Services;

namespace UltimateManager.ViewModels;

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
    public IReadOnlyList<string> ReminderOptions { get; } = ["5 minutes avant", "10 minutes avant", "15 minutes avant", "30 minutes avant", "1 heure avant", "2 heures avant", "1 jour avant"];

    [ObservableProperty] private string title = string.Empty;
    [ObservableProperty] private DateTime meetingDate = DateTime.Today;
    [ObservableProperty] private string startHourText = "09";
    [ObservableProperty] private string startMinuteText = "00";
    [ObservableProperty] private string endHourText = "10";
    [ObservableProperty] private string endMinuteText = "00";
    [ObservableProperty] private bool isAllDay;
    [ObservableProperty] private string location = string.Empty;
    [ObservableProperty] private string notes = string.Empty;
    [ObservableProperty] private Client? selectedContact;
    [ObservableProperty] private bool reminderEnabled = true;
    [ObservableProperty] private string reminderLeadTimeLabel = "15 minutes avant";
    [ObservableProperty] private string statusLabel = "Prévu";
    [ObservableProperty] private bool isBusy;
    [ObservableProperty] private string errorMessage = string.Empty;
    [ObservableProperty] private bool isExistingMeeting;

    public bool HasSelectedContact => SelectedContact is not null;
    public bool IsReminderDelayVisible => ReminderEnabled;
    partial void OnSelectedContactChanged(Client? value) => OnPropertyChanged(nameof(HasSelectedContact));
    partial void OnReminderEnabledChanged(bool value) => OnPropertyChanged(nameof(IsReminderDelayVisible));

    public MeetingStatus Status
    {
        get => StatusLabel switch { "Terminé" => MeetingStatus.Completed, "Annulé" => MeetingStatus.Cancelled, _ => MeetingStatus.Planned };
        set => StatusLabel = value switch { MeetingStatus.Completed => "Terminé", MeetingStatus.Cancelled => "Annulé", _ => "Prévu" };
    }

    public async Task LoadAsync(Guid? meetingId = null, Guid? contactId = null, CancellationToken cancellationToken = default)
    {
        IsBusy = true;
        ErrorMessage = string.Empty;
        try
        {
            Contacts.Clear();
            foreach (var contact in (await _clientService.GetAllAsync(cancellationToken)).OrderBy(item => item.FullName)) Contacts.Add(contact);
            Meeting meeting;
            if (meetingId is Guid id && id != Guid.Empty)
            {
                meeting = await _meetingService.GetByIdAsync(id, cancellationToken) ?? throw new InvalidOperationException("Ce rendez-vous n’existe plus.");
                IsExistingMeeting = true;
            }
            else
            {
                var now = DateTime.Now;
                var roundedMinutes = ((now.Minute + 29) / 30) * 30;
                var start = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0).AddMinutes(roundedMinutes);
                if (start.Date > now.Date) start = now.Date.AddDays(1).AddHours(9);
                meeting = new Meeting { Id = Guid.Empty, StartAt = start, EndAt = start.AddHours(1), ContactId = contactId, ReminderEnabled = true, ReminderMinutesBefore = 15 };
                IsExistingMeeting = false;
            }
            _meetingId = meeting.Id;
            _createdAt = meeting.CreatedAt;
            Title = meeting.Title;
            MeetingDate = meeting.StartAt.Date;
            SetStartTime(meeting.StartAt.TimeOfDay);
            SetEndTime(meeting.EndAt.TimeOfDay);
            IsAllDay = meeting.IsAllDay;
            Location = meeting.Location;
            Notes = meeting.Notes;
            Status = meeting.Status;
            ReminderEnabled = meeting.ReminderEnabled;
            ReminderLeadTimeLabel = ReminderOptions.FirstOrDefault(option => GetReminderMinutes(option) == meeting.ReminderMinutesBefore) ?? "15 minutes avant";
            SelectedContact = meeting.ContactId is Guid selectedId ? Contacts.FirstOrDefault(contact => contact.Id == selectedId) : null;
        }
        finally { IsBusy = false; }
    }

    public void AdjustStartMinutes(int offset) => AdjustTime(offset, true);
    public void AdjustEndMinutes(int offset) => AdjustTime(offset, false);
    private void AdjustTime(int offset, bool isStart)
    {
        var valid = TryGetTime(isStart, out var current);
        if (!valid) current = isStart ? new TimeSpan(9, 0, 0) : new TimeSpan(10, 0, 0);
        var total = ((int)current.TotalMinutes + offset) % 1440;
        if (total < 0) total += 1440;
        var adjusted = TimeSpan.FromMinutes(total);
        if (isStart) { StartHourText = adjusted.Hours.ToString("00"); StartMinuteText = adjusted.Minutes.ToString("00"); }
        else { EndHourText = adjusted.Hours.ToString("00"); EndMinuteText = adjusted.Minutes.ToString("00"); }
    }

    public Task<IReadOnlyList<Meeting>> GetConflictsAsync(CancellationToken cancellationToken = default)
    {
        if (!IsAllDay && (!TryGetTime(true, out _) || !TryGetTime(false, out _))) return Task.FromResult<IReadOnlyList<Meeting>>([]);
        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : GetTime(true));
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(GetTime(false));
        if (Status == MeetingStatus.Cancelled || end <= start) return Task.FromResult<IReadOnlyList<Meeting>>([]);
        return _meetingService.GetConflictsAsync(start, end, _meetingId == Guid.Empty ? null : _meetingId, cancellationToken);
    }

    public async Task<bool> SaveAsync(CancellationToken cancellationToken = default)
    {
        ErrorMessage = string.Empty;
        if (string.IsNullOrWhiteSpace(Title)) { ErrorMessage = "Le titre du rendez-vous est obligatoire."; return false; }
        if (!IsAllDay && (!TryGetTime(true, out _) || !TryGetTime(false, out _))) { ErrorMessage = "Saisissez une heure valide au format 24 h (00 à 23) et des minutes (00 à 59)."; return false; }
        var start = MeetingDate.Date.Add(IsAllDay ? TimeSpan.Zero : GetTime(true));
        var end = IsAllDay ? start.AddDays(1) : MeetingDate.Date.Add(GetTime(false));
        if (!IsAllDay && end <= start) { ErrorMessage = "L’heure de fin doit être postérieure à l’heure de début."; return false; }
        try
        {
            IsBusy = true;
            var meeting = await _meetingService.SaveAsync(new Meeting
            {
                Id = _meetingId, CreatedAt = _createdAt, Title = Title.Trim(), StartAt = start, EndAt = end,
                IsAllDay = IsAllDay, Location = Location, Notes = Notes, ContactId = SelectedContact?.Id, Status = Status,
                ReminderEnabled = ReminderEnabled, ReminderMinutesBefore = GetReminderMinutes(ReminderLeadTimeLabel)
            }, cancellationToken);
            _meetingId = meeting.Id;
            IsExistingMeeting = true;
            try { await _backupService.SaveAfterChangeAsync(cancellationToken); }
            catch (Exception exception) { AppendWarning($"Le rendez-vous est enregistré, mais la sauvegarde automatique a échoué : {exception.Message}"); }
            try
            {
                if (!await _reminderService.ScheduleAsync(meeting, cancellationToken))
                    AppendWarning("Le rendez-vous est enregistré, mais l’autorisation de notification n’a pas été accordée. Vous pouvez l’activer dans les réglages du téléphone.");
            }
            catch (Exception exception) { AppendWarning($"Le rendez-vous est enregistré, mais le rappel n’a pas pu être programmé : {exception.Message}"); }
            return true;
        }
        catch (Exception exception) { ErrorMessage = exception.Message; return false; }
        finally { IsBusy = false; }
    }

    public async Task DeleteAsync(CancellationToken cancellationToken = default)
    {
        if (_meetingId == Guid.Empty) return;
        ErrorMessage = string.Empty;
        await _meetingService.DeleteAsync(_meetingId, cancellationToken);
        try { await _reminderService.CancelAsync(_meetingId, cancellationToken); }
        catch (Exception exception) { AppendWarning($"Le rendez-vous est supprimé, mais son rappel n’a pas pu être annulé : {exception.Message}"); }
        try { await _backupService.SaveAfterChangeAsync(cancellationToken); }
        catch (Exception exception) { AppendWarning($"Le rendez-vous est supprimé, mais la sauvegarde automatique a échoué : {exception.Message}"); }
    }

    private bool TryGetTime(bool isStart, out TimeSpan time)
    {
        var hourText = isStart ? StartHourText : EndHourText;
        var minuteText = isStart ? StartMinuteText : EndMinuteText;
        if (int.TryParse(hourText, out var hour) && int.TryParse(minuteText, out var minute) && hour is >= 0 and <= 23 && minute is >= 0 and <= 59)
        { time = new TimeSpan(hour, minute, 0); return true; }
        time = default; return false;
    }
    private TimeSpan GetTime(bool isStart) => TryGetTime(isStart, out var time) ? time : TimeSpan.Zero;
    private void SetStartTime(TimeSpan time) { StartHourText = time.Hours.ToString("00"); StartMinuteText = time.Minutes.ToString("00"); }
    private void SetEndTime(TimeSpan time) { EndHourText = time.Hours.ToString("00"); EndMinuteText = time.Minutes.ToString("00"); }
    private static int GetReminderMinutes(string option) => option switch
    {
        "5 minutes avant" => 5, "10 minutes avant" => 10, "30 minutes avant" => 30,
        "1 heure avant" => 60, "2 heures avant" => 120, "1 jour avant" => 1440, _ => 15
    };
    private void AppendWarning(string warning) => ErrorMessage = string.IsNullOrWhiteSpace(ErrorMessage) ? warning : $"{ErrorMessage}\n{warning}";
}
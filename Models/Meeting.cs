using System.Globalization;
using SQLite;

namespace UltimateManager.Models;

public enum MeetingStatus
{
    Planned,
    Completed,
    Cancelled
}

[Table("Meetings")]
public sealed class Meeting
{
    [PrimaryKey]
    public Guid Id { get; set; }

    [Indexed]
    public Guid WorkspaceId { get; set; }

    [Indexed]
    public Guid? ContactId { get; set; }

    [Indexed]
    public DateTime StartAt { get; set; }

    public DateTime EndAt { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsAllDay { get; set; }
    public bool ReminderEnabled { get; set; } = true;
    public int ReminderMinutesBefore { get; set; } = 15;
    public string Location { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public MeetingStatus Status { get; set; } = MeetingStatus.Planned;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    [Ignore]
    public string ContactName { get; set; } = string.Empty;

    [Ignore]
    public string DateDisplay => IsAllDay
        ? StartAt.ToString("dddd d MMMM yyyy", CultureInfo.CurrentCulture)
        : StartAt.ToString("dddd d MMMM yyyy · HH:mm", CultureInfo.CurrentCulture);

    [Ignore]
    public string TimeDisplay => IsAllDay
        ? "Toute la journée"
        : $"{StartAt:HH:mm} – {EndAt:HH:mm}";

    [Ignore]
    public string ContactDisplay => string.IsNullOrWhiteSpace(ContactName) ? "Sans contact associé" : ContactName;

    [Ignore]
    public string StatusDisplay => Status switch
    {
        MeetingStatus.Completed => "Terminé",
        MeetingStatus.Cancelled => "Annulé",
        _ => "Prévu"
    };
}

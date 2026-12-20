using UltimateManager.Domain.Enums;
using UltimateManager.Domain.ValueObjects;

namespace UltimateManager.Domain.Entities;

/// <summary>
/// A workspace-owned appointment that may optionally reference a Contact.
/// It contains no persistence or presentation concerns.
/// </summary>
public sealed class Meeting
{
    public Guid Id { get; set; }
    public Guid WorkspaceId { get; set; }
    public Guid? ContactId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Title { get; set; } = string.Empty;
    public bool IsAllDay { get; set; }
    public bool ReminderEnabled { get; set; }
    public int ReminderMinutesBefore { get; set; } = 15;
    public AddressValue? MeetingAddress { get; set; }
    public string Location { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public MeetingStatus Status { get; set; } = MeetingStatus.Planned;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    public MeetingTimeRange GetTimeRange() => MeetingTimeRange.Create(StartAt, EndAt);

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Title))
            throw new ArgumentException("Le titre du rendez-vous est obligatoire.", nameof(Title));

        _ = GetTimeRange();
    }
}

using SQLite;
using UltimateManager.Domain.Meetings;

namespace UltimateManager.Infrastructure.Persistence.Entities;

/// <summary>SQLite row preserving the existing Meetings table contract.</summary>
[Table("Meetings")]
public sealed class MeetingRow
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
}

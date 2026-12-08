using UltimateManager.Domain.Meetings;
using UltimateManager.Infrastructure.Persistence.Entities;

namespace UltimateManager.Infrastructure.Persistence.Mappers;

/// <summary>Maps the Meetings SQLite row without leaking persistence attributes into Domain.</summary>
public static class MeetingMapper
{
    public static Meeting ToDomain(MeetingRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        ContactId = row.ContactId,
        StartAt = row.StartAt,
        EndAt = row.EndAt,
        Title = row.Title,
        IsAllDay = row.IsAllDay,
        ReminderEnabled = row.ReminderEnabled,
        ReminderMinutesBefore = row.ReminderMinutesBefore,
        Location = row.Location,
        Notes = row.Notes,
        Status = row.Status,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };

    public static MeetingRow ToRow(Meeting meeting) => new()
    {
        Id = meeting.Id,
        WorkspaceId = meeting.WorkspaceId,
        ContactId = meeting.ContactId,
        StartAt = meeting.StartAt,
        EndAt = meeting.EndAt,
        Title = meeting.Title,
        IsAllDay = meeting.IsAllDay,
        ReminderEnabled = meeting.ReminderEnabled,
        ReminderMinutesBefore = meeting.ReminderMinutesBefore,
        Location = meeting.Location,
        Notes = meeting.Notes,
        Status = meeting.Status,
        CreatedAt = meeting.CreatedAt,
        UpdatedAt = meeting.UpdatedAt
    };
}

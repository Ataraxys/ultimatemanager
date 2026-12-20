using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
using UltimateManager.Models;

namespace UltimateManager.Services;

public interface IMeetingReminderService
{
    Task<bool> ScheduleAsync(Meeting meeting, CancellationToken cancellationToken = default);
    Task CancelAsync(Guid meetingId);
}

/// <summary>
/// Schedules one local reminder per appointment. Notification IDs are stable across app launches.
/// </summary>
public sealed class MeetingReminderService : IMeetingReminderService
{
    public async Task<bool> ScheduleAsync(Meeting meeting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        cancellationToken.ThrowIfCancellationRequested();

        var notificationId = GetNotificationId(meeting.Id);
        LocalNotificationCenter.Current.Cancel(notificationId);

        if (!meeting.ReminderEnabled || meeting.Status != UltimateManager.Domain.Enums.MeetingStatus.Planned)
            return true;

        var reminderAt = meeting.StartAt.AddMinutes(-Math.Clamp(meeting.ReminderMinutesBefore, 1, 10080));
        var localReminderAt = DateTime.SpecifyKind(reminderAt, DateTimeKind.Local);
        if (localReminderAt <= DateTime.Now)
            return true;

        if (!await LocalNotificationCenter.Current.AreNotificationsEnabled() &&
            !await LocalNotificationCenter.Current.RequestNotificationPermission())
            return false;

        var request = new NotificationRequest
        {
            NotificationId = notificationId,
            Title = "Rendez-vous à venir",
            Description = $"{meeting.Title} commence {GetReminderDescription(meeting.ReminderMinutesBefore)}.",
            ReturningData = meeting.Id.ToString(),
            Schedule =
            {
                NotifyTime = new DateTimeOffset(localReminderAt)
            }
        };

        await LocalNotificationCenter.Current.Show(request);
        return true;
    }

    public Task CancelAsync(Guid meetingId)
    {
        if (meetingId != Guid.Empty)
            LocalNotificationCenter.Current.Cancel(GetNotificationId(meetingId));
        return Task.CompletedTask;
    }

    private static int GetNotificationId(Guid meetingId)
    {
        var id = BitConverter.ToInt32(meetingId.ToByteArray(), 0) & 0x7fffffff;
        return id == 0 ? 1 : id;
    }

    private static string GetReminderDescription(int minutes) => minutes switch
    {
        5 => "dans 5 minutes",
        10 => "dans 10 minutes",
        15 => "dans 15 minutes",
        30 => "dans 30 minutes",
        60 => "dans une heure",
        1440 => "dans 24 heures",
        _ => $"dans {minutes} minutes"
    };
}

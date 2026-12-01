using System.Security.Cryptography;
using Plugin.LocalNotification;
using Plugin.LocalNotification.Core.Models;
using UltimateManager.Models;

namespace UltimateManager.Services;

public sealed class LocalMeetingReminderService : IMeetingReminderService
{
    public async Task<bool> ScheduleAsync(Meeting meeting, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(meeting);
        cancellationToken.ThrowIfCancellationRequested();
        if (meeting.Id == Guid.Empty)
            throw new ArgumentException("Le rendez-vous doit être enregistré avant de programmer son rappel.", nameof(meeting));

        var notificationId = GetNotificationId(meeting.Id);
        LocalNotificationCenter.Current.Cancel(notificationId);
        if (!meeting.ReminderEnabled || meeting.Status != MeetingStatus.Planned)
            return true;

        var reminderAt = meeting.StartAt.AddMinutes(-Math.Max(1, meeting.ReminderMinutesBefore));
        var localReminderAt = new DateTimeOffset(DateTime.SpecifyKind(reminderAt, DateTimeKind.Local));
        if (localReminderAt <= DateTimeOffset.Now)
            return true;

        if (!await LocalNotificationCenter.Current.AreNotificationsEnabled() &&
            !await LocalNotificationCenter.Current.RequestNotificationPermission())
            return false;

        cancellationToken.ThrowIfCancellationRequested();
        var leadTime = FormatLeadTime(meeting.ReminderMinutesBefore);
        await LocalNotificationCenter.Current.Show(new NotificationRequest
        {
            NotificationId = notificationId,
            Title = "Rappel de rendez-vous",
            Description = $"{meeting.Title} · dans {leadTime}",
            ReturningData = meeting.Id.ToString(),
            Schedule =
            {
                NotifyTime = localReminderAt,
                RepeatType = NotificationRepeat.No
            }
        });
        return true;
    }

    public Task CancelAsync(Guid meetingId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (meetingId != Guid.Empty)
            LocalNotificationCenter.Current.Cancel(GetNotificationId(meetingId));
        return Task.CompletedTask;
    }

    private static int GetNotificationId(Guid meetingId)
    {
        var hash = SHA256.HashData(meetingId.ToByteArray());
        var id = BitConverter.ToInt32(hash, 0) & int.MaxValue;
        return id == 0 ? 1 : id;
    }

    private static string FormatLeadTime(int minutes) => minutes switch
    {
        60 => "1 heure",
        120 => "2 heures",
        1440 => "1 jour",
        _ => $"{minutes} minutes"
    };
}

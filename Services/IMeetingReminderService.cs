using UltimateManager.Models;

namespace UltimateManager.Services;

public interface IMeetingReminderService
{
    Task<bool> ScheduleAsync(Meeting meeting, CancellationToken cancellationToken = default);
    Task CancelAsync(Guid meetingId, CancellationToken cancellationToken = default);
}

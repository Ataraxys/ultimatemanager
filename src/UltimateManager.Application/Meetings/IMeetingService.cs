using UltimateManager.Domain.Meetings;

namespace UltimateManager.Application.Meetings;

/// <summary>Application operations for scheduling and managing meetings.</summary>
public interface IMeetingService
{
    Task<IReadOnlyList<Meeting>> GetBetweenAsync(DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Meeting>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default);
    Task<Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Meeting>> GetConflictsAsync(DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null, CancellationToken cancellationToken = default);
    Task<Meeting> SaveAsync(Meeting meeting, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid meetingId, CancellationToken cancellationToken = default);
    Task DetachContactAsync(Guid contactId, CancellationToken cancellationToken = default);
}

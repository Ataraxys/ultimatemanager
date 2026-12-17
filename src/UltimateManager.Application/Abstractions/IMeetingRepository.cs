using UltimateManager.Domain.Entities;

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Workspace-scoped persistence port for appointments.
/// Implementations validate optional Contact ownership in the same workspace.
/// </summary>
public interface IMeetingRepository
{
    Task<IReadOnlyList<Meeting>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Meeting>> GetBetweenAsync(DateTime startInclusive, DateTime endExclusive, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Meeting>> GetForContactAsync(Guid contactId, CancellationToken cancellationToken = default);
    Task<Meeting?> GetByIdAsync(Guid meetingId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Meeting>> GetConflictsAsync(DateTime startInclusive, DateTime endExclusive, Guid? excludeMeetingId = null, CancellationToken cancellationToken = default);
    Task<Meeting> SaveAsync(Meeting meeting, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid meetingId, CancellationToken cancellationToken = default);
    Task DetachContactAsync(Guid contactId, CancellationToken cancellationToken = default);
}

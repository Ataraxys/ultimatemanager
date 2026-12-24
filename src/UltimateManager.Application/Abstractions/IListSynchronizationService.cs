namespace UltimateManager.Application.Abstractions;

/// <summary>Synchronizes source-backed list records while preserving fields not owned by the source.</summary>
public interface IListSynchronizationService
{
    Task<ListSynchronizationResult> SynchronizeAsync(Guid listId, Guid? contextEntityId = null,
        string? contextEntityType = null, CancellationToken cancellationToken = default);
}

public sealed record ListSynchronizationResult(
    Guid ListId,
    int CreatedRecords,
    int UpdatedRecords,
    int MarkedOutOfCriteria,
    int TotalSourceOccurrences);

namespace UltimateManager.Services;

public sealed record AgendaHistoryPreviewItem(
    string DateText,
    string TimeText,
    string Subject,
    string Status);

public sealed record AgendaHistoryPreviewResult(
    IReadOnlyList<AgendaHistoryPreviewItem> Items,
    int TotalCount,
    int MaxVisibleOccurrences);

public interface IAgendaHistoryPreviewService
{
    Task<AgendaHistoryPreviewResult> GetPreviewAsync(
        Guid contactId,
        bool isExpanded = false,
        CancellationToken cancellationToken = default);
}

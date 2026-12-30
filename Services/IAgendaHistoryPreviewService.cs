namespace UltimateManager.Services;

public sealed record AgendaHistoryPreviewField(
    string Label,
    string Value);

public sealed record AgendaHistoryPreviewItem(
    Guid RecordId,
    string DateText,
    string TimeText,
    string Subject,
    string Status,
    IReadOnlyList<AgendaHistoryPreviewField> Fields);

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

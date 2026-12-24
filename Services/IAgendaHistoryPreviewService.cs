namespace UltimateManager.Services;

public sealed record AgendaHistoryPreviewItem(
    string DateText,
    string TimeText,
    string Subject,
    string Status);

public interface IAgendaHistoryPreviewService
{
    Task<IReadOnlyList<AgendaHistoryPreviewItem>> GetPreviewAsync(
        Guid contactId,
        CancellationToken cancellationToken = default);
}

namespace UltimateManager.Services;

public sealed record AgendaHistoryPreviewItem(
    Guid RecordId,
    string DateText,
    string TimeText,
    string Subject,
    string Status,
    string Client,
    string Location,
    string Summary,
    bool IsDateVisible,
    bool IsTimeVisible,
    bool IsSubjectVisible,
    bool IsStatusVisible,
    bool IsClientVisible,
    bool IsLocationVisible,
    bool IsSummaryVisible)
{
    public string DateDayText =>
        DateTime.TryParse(DateText, System.Globalization.CultureInfo.CurrentCulture,
            System.Globalization.DateTimeStyles.None, out var date)
            ? date.ToString("dd", System.Globalization.CultureInfo.CurrentCulture)
            : DateText;
    public string DateMonthText =>
        DateTime.TryParse(DateText, System.Globalization.CultureInfo.CurrentCulture,
            System.Globalization.DateTimeStyles.None, out var date)
            ? date.ToString("MMM", System.Globalization.CultureInfo.GetCultureInfo("fr-FR")).ToUpperInvariant()
            : string.Empty;
    public bool IsDateTileVisible => IsDateVisible || IsTimeVisible;
}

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

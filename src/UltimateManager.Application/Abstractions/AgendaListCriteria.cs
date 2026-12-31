namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Agenda source criteria. Missing date boundaries include both past and future
/// appointments; the end boundary is exclusive.
/// </summary>
public sealed record AgendaListCriteria(
    bool IncludeCancelled = false,
    bool OnlyPast = false,
    bool OnlyFuture = false,
    DateTime? StartAtOrAfter = null,
    DateTime? StartAtBefore = null,
    Guid? ContactId = null,
    Guid? RequiredBlockId = null,
    Guid? SummaryFieldId = null,
    Guid? CommentsFieldId = null,
    Guid? DocumentsFieldId = null,
    Guid? UrlFieldId = null);

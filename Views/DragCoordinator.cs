namespace UltimateManager.Views;

/// <summary>
/// Owns the logical drag session and validates insertion levels independently
/// from the visual event handlers. A drag can only target compatible siblings;
/// the source itself is never a valid target.
/// </summary>
internal sealed class DragCoordinator
{
    public enum DragKind { None, Block, Field }

    public DragKind Kind { get; private set; }
    public Guid SourceId { get; private set; }
    public Guid ParentBlockId { get; private set; }
    public bool IsActive => Kind != DragKind.None;
    public bool IsBlockDrag => Kind == DragKind.Block;
    public bool IsFieldDrag => Kind == DragKind.Field;

    public void Begin(DragKind kind, Guid sourceId, Guid parentBlockId = default)
    {
        if (kind == DragKind.None)
            throw new ArgumentOutOfRangeException(nameof(kind));

        Kind = kind;
        SourceId = sourceId;
        ParentBlockId = parentBlockId;
    }

    public bool CanTargetBlock(Guid targetBlockId, Guid targetStandaloneFieldId, bool isStandaloneGroup) =>
        IsBlockDrag &&
        (isStandaloneGroup ? targetStandaloneFieldId != SourceId : targetBlockId != SourceId);

    public bool CanTargetField(Guid targetFieldId, Guid targetParentBlockId) =>
        IsFieldDrag &&
        targetFieldId != SourceId &&
        targetParentBlockId == ParentBlockId &&
        ParentBlockId != Guid.Empty;

    public bool CanTargetBlockEnd(Guid targetBlockId) =>
        IsFieldDrag && ParentBlockId != Guid.Empty && targetBlockId == ParentBlockId;

    public void End()
    {
        Kind = DragKind.None;
        SourceId = Guid.Empty;
        ParentBlockId = Guid.Empty;
    }
}

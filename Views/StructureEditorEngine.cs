namespace UltimateManager.Views;

/// <summary>
/// Owns the logical drag session and validates insertion levels independently
/// from the visual event handlers. A drag can only target compatible siblings;
/// the source itself is never a valid target.
/// </summary>
internal sealed class StructureEditorEngine
{
    public enum DragKind { None, Block, Field, Page, List }

    public DragKind Kind { get; private set; }
    public Guid SourceId { get; private set; }
    public Guid ParentBlockId { get; private set; }
    public string? SourceKey { get; private set; }
    public bool IsActive => Kind != DragKind.None;
    public bool IsBlockDrag => Kind == DragKind.Block;
    public bool IsFieldDrag => Kind == DragKind.Field;
    public bool IsPageDrag => Kind == DragKind.Page;
    public bool IsListDrag => Kind == DragKind.List;

    public void Begin(
        DragKind kind,
        Guid sourceId,
        Guid parentBlockId = default,
        string? sourceKey = null)
    {
        if (kind == DragKind.None)
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (IsActive)
            throw new InvalidOperationException("Une session de glisser-déposer est déjà active.");
        if (kind == DragKind.List)
        {
            if (sourceId != Guid.Empty || string.IsNullOrWhiteSpace(sourceKey))
                throw new ArgumentException("Une liste doit être identifiée par une clé non vide.", nameof(sourceKey));
        }
        else if (sourceId == Guid.Empty || !string.IsNullOrWhiteSpace(sourceKey))
        {
            throw new ArgumentException("La source du glisser-déposer doit avoir un identifiant valide.", nameof(sourceId));
        }

        if (kind == DragKind.Field && parentBlockId == Guid.Empty)
            throw new ArgumentException("Un champ déplaçable doit appartenir à un bloc.", nameof(parentBlockId));
        if (kind != DragKind.Field && parentBlockId != Guid.Empty)
            throw new ArgumentException("Seul un champ possède un bloc parent.", nameof(parentBlockId));

        Kind = kind;
        SourceId = sourceId;
        ParentBlockId = parentBlockId;
        SourceKey = sourceKey;
    }

    public static double GetEdgeScrollDelta(
        double position,
        double extent,
        double edgeThreshold = 72,
        double maxSpeed = 8)
    {
        if (!double.IsFinite(position) || !double.IsFinite(extent) ||
            !double.IsFinite(edgeThreshold) || !double.IsFinite(maxSpeed) ||
            extent <= 0 || edgeThreshold <= 0 || maxSpeed <= 0)
            return 0;

        if (position <= 0) return -maxSpeed;
        if (position >= extent) return maxSpeed;

        var distanceToStart = position;
        var distanceToEnd = extent - position;
        if (distanceToStart < edgeThreshold && distanceToStart <= distanceToEnd)
            return -maxSpeed * (1 - Math.Clamp(distanceToStart / edgeThreshold, 0, 1));
        if (distanceToEnd < edgeThreshold)
            return maxSpeed * (1 - Math.Clamp(distanceToEnd / edgeThreshold, 0, 1));

        return 0;
    }

    public bool CanTargetBlock(Guid targetBlockId, Guid targetStandaloneFieldId, bool isStandaloneGroup) =>
        (IsBlockDrag || IsListDrag) &&
        (isStandaloneGroup
            ? targetStandaloneFieldId != Guid.Empty && (!IsBlockDrag || targetStandaloneFieldId != SourceId)
            : targetBlockId != Guid.Empty && (!IsBlockDrag || targetBlockId != SourceId));

    public bool CanTargetList(string? targetListKey) =>
        !string.IsNullOrWhiteSpace(targetListKey) &&
        (IsBlockDrag ||
         (IsListDrag && !string.Equals(targetListKey, SourceKey, StringComparison.OrdinalIgnoreCase)));

    public bool CanTargetField(Guid targetFieldId, Guid targetParentBlockId) =>
        IsFieldDrag &&
        targetFieldId != Guid.Empty &&
        targetFieldId != SourceId &&
        targetParentBlockId == ParentBlockId &&
        ParentBlockId != Guid.Empty;

    public bool CanTargetPage(Guid targetPageId) =>
        IsPageDrag && targetPageId != Guid.Empty && targetPageId != SourceId;

    public bool CanTargetBlockEnd(Guid targetBlockId) =>
        IsFieldDrag && ParentBlockId != Guid.Empty && targetBlockId != Guid.Empty && targetBlockId == ParentBlockId;

    public bool IsNoOpInsertion(int sourceIndex, int insertionIndexAfterRemoval) =>
        sourceIndex >= 0 && insertionIndexAfterRemoval == sourceIndex;

    /// <summary>
    /// Returns the two visible "before sibling" slots that preserve a source's
    /// current position: immediately before the source and immediately before
    /// its next sibling. The caller may render both as disabled affordances.
    /// </summary>
    public static IReadOnlySet<int> GetNoOpInsertionTargetIndices(int sourceIndex, int itemCount)
    {
        if (sourceIndex < 0 || sourceIndex >= itemCount)
            return new HashSet<int>();

        var result = new HashSet<int> { sourceIndex };
        if (sourceIndex + 1 < itemCount)
            result.Add(sourceIndex + 1);
        return result;
    }

    /// <summary>
    /// Resolves an insertion edge relative to a sibling, accounting for the
    /// source removal first. Returns false when the resulting position is the
    /// source's current position, so adjacent no-op zones are never accepted.
    /// </summary>
    public bool TryGetSiblingInsertionIndex(
        int sourceIndex,
        int targetIndex,
        int itemCount,
        bool insertAfter,
        out int insertionIndex)
    {
        insertionIndex = -1;
        if (sourceIndex < 0 || sourceIndex >= itemCount ||
            targetIndex < 0 || targetIndex >= itemCount)
            return false;

        var rawInsertionIndex = targetIndex + (insertAfter ? 1 : 0);
        insertionIndex = rawInsertionIndex - (sourceIndex < rawInsertionIndex ? 1 : 0);
        return CanInsertAt(sourceIndex, insertionIndex, itemCount);
    }

    /// <summary>
    /// Resolves the final index for a drop immediately before a sibling.
    /// The index is calculated after removing the source, so moving down
    /// does not shift the target incorrectly. Returns false for no-op or
    /// invalid indices; callers must not mutate their collection then.
    /// </summary>
    public bool TryGetFieldInsertionIndex(
        int sourceIndex,
        int targetIndex,
        int itemCount,
        out int insertionIndex)
    {
        insertionIndex = -1;
        if (sourceIndex < 0 || sourceIndex >= itemCount ||
            targetIndex < 0 || targetIndex >= itemCount ||
            sourceIndex == targetIndex)
            return false;

        insertionIndex = sourceIndex < targetIndex ? targetIndex - 1 : targetIndex;
        return CanInsertAt(sourceIndex, insertionIndex, itemCount);
    }

    public bool CanInsertAt(int sourceIndex, int insertionIndexAfterRemoval, int itemCount) =>
        sourceIndex >= 0 && sourceIndex < itemCount &&
        insertionIndexAfterRemoval >= 0 && insertionIndexAfterRemoval < itemCount &&
        !IsNoOpInsertion(sourceIndex, insertionIndexAfterRemoval);

    public void End()
    {
        Kind = DragKind.None;
        SourceId = Guid.Empty;
        ParentBlockId = Guid.Empty;
        SourceKey = null;
    }

}
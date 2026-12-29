namespace UltimateManager.Views;

/// <summary>
/// Owns the logical drag session and validates insertion levels independently
/// from the visual event handlers. A drag can only target compatible siblings;
/// the source itself is never a valid target.
/// </summary>
internal sealed class DragCoordinator
{
    public enum DragKind { None, Block, Field, Page }

    public DragKind Kind { get; private set; }
    public Guid SourceId { get; private set; }
    public Guid ParentBlockId { get; private set; }
    public bool IsActive => Kind != DragKind.None;
    public bool IsBlockDrag => Kind == DragKind.Block;
    public bool IsFieldDrag => Kind == DragKind.Field;
    public bool IsPageDrag => Kind == DragKind.Page;

    public void Begin(DragKind kind, Guid sourceId, Guid parentBlockId = default)
    {
        if (kind == DragKind.None)
            throw new ArgumentOutOfRangeException(nameof(kind));
        if (sourceId == Guid.Empty)
            throw new ArgumentException("La source du glisser-déposer doit avoir un identifiant valide.", nameof(sourceId));
        if (IsActive)
            throw new InvalidOperationException("Une session de glisser-déposer est déjà active.");

        Kind = kind;
        SourceId = sourceId;
        ParentBlockId = parentBlockId;
    }

    public bool CanTargetBlock(Guid targetBlockId, Guid targetStandaloneFieldId, bool isStandaloneGroup) =>
        IsBlockDrag &&
        (isStandaloneGroup
            ? targetStandaloneFieldId != Guid.Empty && targetStandaloneFieldId != SourceId
            : targetBlockId != Guid.Empty && targetBlockId != SourceId);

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

    public void End()
    {
        Kind = DragKind.None;
        SourceId = Guid.Empty;
        ParentBlockId = Guid.Empty;
    }

}

/// <summary>
/// Parses the portable text payload used when a platform omits custom drag properties.
/// The payload kind is validated before reading its identifier, preventing a page ID
/// from being mistaken for a block or field ID.
/// </summary>
internal static class DragPayloadParser
{
    public static bool TryGetGuid(string? dragText, string key, out Guid value)
    {
        value = Guid.Empty;
        var parts = (dragText ?? string.Empty).Split('|');
        if (parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal))
            return false;

        var (expectedKind, index) = key switch
        {
            "client-block-id" => ("block", 2),
            "client-field-id" => ("field", 2),
            "client-page-id" => ("page", 2),
            "client-field-block-id" => ("field", 3),
            _ => (string.Empty, -1)
        };

        if (index < 0 ||
            !string.Equals(parts[1], expectedKind, StringComparison.Ordinal) ||
            index >= parts.Length ||
            !Guid.TryParse(parts[index], out value))
            return false;

        return key == "client-field-block-id" || value != Guid.Empty;
    }
}

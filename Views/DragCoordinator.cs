namespace UltimateManager.Views;

/// <summary>
/// Owns the logical drag session and validates insertion levels independently
/// from the visual event handlers. A drag can only target compatible siblings;
/// the source itself is never a valid target.
/// </summary>
internal sealed class DragCoordinator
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

    public void End()
    {
        Kind = DragKind.None;
        SourceId = Guid.Empty;
        ParentBlockId = Guid.Empty;
        SourceKey = null;
    }

}

/// <summary>
/// Parses the portable text payload used when a platform omits custom drag properties.
/// The payload kind is validated before reading its identifier, preventing a page ID
/// from being mistaken for a block or field ID.
/// </summary>
internal static class DragPayloadParser
{
    public static bool TryGetGuid(
        string? dragText,
        string key,
        bool hasCustomProperty,
        string? customPropertyValue,
        out Guid value)
    {
        value = Guid.Empty;
        var hasPayload = TryGetGuid(dragText, key, out var payloadValue);

        if (!hasCustomProperty)
        {
            value = payloadValue;
            return hasPayload;
        }

        if (!Guid.TryParse(customPropertyValue, out var propertyValue) ||
            (key != "client-field-block-id" && propertyValue == Guid.Empty))
            return false;

        if (!string.IsNullOrWhiteSpace(dragText) &&
            (!hasPayload || payloadValue != propertyValue))
            return false;

        value = propertyValue;
        return true;
    }

    public static bool TryGetString(string? dragText, string key, out string value)
    {
        value = string.Empty;
        var parts = (dragText ?? string.Empty).Split('|');
        if (key != "client-list-key" ||
            parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal) ||
            !string.Equals(parts[1], "list", StringComparison.Ordinal))
            return false;

        value = string.Join("|", parts.Skip(2));
        return !string.IsNullOrWhiteSpace(value);
    }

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
    public static bool TryGetString(
        string? dragText,
        string key,
        bool hasCustomProperty,
        string? customPropertyValue,
        out string value)
    {
        value = string.Empty;
        var hasPayload = TryGetString(dragText, key, out var payloadValue);

        if (!hasCustomProperty)
        {
            value = payloadValue;
            return hasPayload;
        }

        if (key != "client-list-key" || string.IsNullOrWhiteSpace(customPropertyValue))
            return false;

        if (!string.IsNullOrWhiteSpace(dragText) &&
            (!hasPayload || !string.Equals(payloadValue, customPropertyValue, StringComparison.OrdinalIgnoreCase)))
            return false;

        value = customPropertyValue;
        return true;
    }

    public static bool TryGetPalette(
        string? dragText,
        bool hasKindProperty,
        string? kindProperty,
        bool hasFieldTypeProperty,
        string? fieldTypeProperty,
        bool hasLabelProperty,
        string? labelProperty,
        out string kind,
        out string fieldType,
        out string label)
    {
        kind = string.Empty;
        fieldType = string.Empty;
        label = string.Empty;

        var hasText = !string.IsNullOrWhiteSpace(dragText);
        var hasPayload = TryGetPalette(dragText, out var payloadKind, out var payloadType, out var payloadLabel);
        if (hasText && !hasPayload)
            return false;

        if (hasKindProperty)
        {
            kind = kindProperty ?? string.Empty;
            if (string.IsNullOrWhiteSpace(kind) ||
                (hasPayload && !string.Equals(kind, payloadKind, StringComparison.Ordinal)))
            {
                kind = string.Empty;
                return false;
            }
        }
        else if (hasPayload)
        {
            kind = payloadKind;
        }
        else
        {
            return false;
        }

        if (string.Equals(kind, "block", StringComparison.Ordinal))
        {
            if ((hasFieldTypeProperty && !string.IsNullOrWhiteSpace(fieldTypeProperty)) ||
                (hasLabelProperty && !string.IsNullOrEmpty(labelProperty)) ||
                (hasPayload && payloadKind != "block"))
            {
                kind = string.Empty;
                return false;
            }

            return true;
        }

        if (!string.Equals(kind, "field", StringComparison.Ordinal))
        {
            kind = string.Empty;
            return false;
        }

        fieldType = hasFieldTypeProperty ? fieldTypeProperty ?? string.Empty : payloadType;
        label = hasLabelProperty ? labelProperty ?? string.Empty : payloadLabel;
        if (string.IsNullOrWhiteSpace(fieldType) ||
            (!hasPayload && (!hasFieldTypeProperty || !hasLabelProperty)) ||
            (hasPayload &&
             (!string.Equals(fieldType, payloadType, StringComparison.OrdinalIgnoreCase) ||
              !string.Equals(label, payloadLabel, StringComparison.Ordinal))))
        {
            kind = string.Empty;
            fieldType = string.Empty;
            label = string.Empty;
            return false;
        }

        return true;
    }

    public static bool TryGetPalette(
        string? dragText,
        out string kind,
        out string fieldType,
        out string label)
    {
        kind = string.Empty;
        fieldType = string.Empty;
        label = string.Empty;

        var parts = (dragText ?? string.Empty).Split('|');
        if (parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal) ||
            !string.Equals(parts[1], "palette", StringComparison.Ordinal))
            return false;

        kind = parts[2];
        if (string.Equals(kind, "block", StringComparison.Ordinal))
            return parts.Length == 3;

        if (!string.Equals(kind, "field", StringComparison.Ordinal) || parts.Length != 5 ||
            string.IsNullOrWhiteSpace(parts[3]))
        {
            kind = string.Empty;
            return false;
        }

        fieldType = parts[3];
        try
        {
            label = Uri.UnescapeDataString(parts[4]);
            return true;
        }
        catch (UriFormatException)
        {
            kind = string.Empty;
            fieldType = string.Empty;
            label = string.Empty;
            return false;
        }
    }

}

namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Pure transformations for the ordered page layout of a dynamic-form template.
/// Persistence, history and UI notifications deliberately remain outside this type.
/// </summary>
public static class DynamicFormPageLayoutOperations
{
    /// <summary>
    /// Adds any template definitions that are not yet assigned to a page to the first page.
    /// The caller supplies the fallback page ID so the transformation remains deterministic.
    /// </summary>
    public static IReadOnlyList<DynamicFormTemplatePage> EnsureAllDefinitionsPlaced(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        IEnumerable<Guid> blockDefinitionIds,
        IEnumerable<Guid> standaloneFieldDefinitionIds,
        Guid fallbackPageId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(blockDefinitionIds);
        ArgumentNullException.ThrowIfNull(standaloneFieldDefinitionIds);

        var result = pages.ToList();
        if (result.Count == 0)
        {
            if (fallbackPageId == Guid.Empty)
                throw new ArgumentException("A non-empty fallback page ID is required when no page exists.", nameof(fallbackPageId));
            result.Add(new DynamicFormTemplatePage(fallbackPageId, "Général", 0, []));
        }

        var assignedBlockIds = result.SelectMany(page => page.Items)
            .Where(item => SameType(item.Type, "Block") && item.BlockId.HasValue)
            .Select(item => item.BlockId!.Value)
            .ToHashSet();
        var assignedFieldIds = result.SelectMany(page => page.Items)
            .Where(item => SameType(item.Type, "Field") && item.FieldId.HasValue)
            .Select(item => item.FieldId!.Value)
            .ToHashSet();

        var additions = blockDefinitionIds
            .Where(id => id != Guid.Empty && !assignedBlockIds.Contains(id))
            .Distinct()
            .Select(id => new DynamicFormTemplatePageItem("Block", id, null, 0))
            .Concat(standaloneFieldDefinitionIds
                .Where(id => id != Guid.Empty && !assignedFieldIds.Contains(id))
                .Distinct()
                .Select(id => new DynamicFormTemplatePageItem("Field", null, id, 0)))
            .ToArray();

        if (additions.Length == 0)
            return result;

        var firstPage = result[0];
        result[0] = firstPage with
        {
            Items = firstPage.Items.Concat(additions.Select((item, index) =>
                item with { DisplayOrder = firstPage.Items.Count + index })).ToArray()
        };
        return result;
    }


    /// <summary>
    /// Creates a new page from already-created definition references, preserving the
    /// source page's order while ensuring the page identity and item identities are new.
    /// </summary>
    public static DynamicFormTemplatePage CreateDuplicatedPage(
        DynamicFormTemplatePage source,
        Guid newPageId,
        IReadOnlyList<DynamicFormTemplatePageItem> copiedItems,
        int displayOrder)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(copiedItems);
        if (newPageId == Guid.Empty || newPageId == source.Id)
            throw new ArgumentException("A duplicate page must have a distinct, non-empty ID.", nameof(newPageId));

        if (displayOrder < 0)
            throw new ArgumentOutOfRangeException(nameof(displayOrder));

        var items = copiedItems
            .OrderBy(item => item.DisplayOrder)
            .Select((item, index) => item with { DisplayOrder = index })
            .ToArray();
        if (items.Any(item =>
            SameType(item.Type, "Block")
                ? !item.BlockId.HasValue || item.BlockId.Value == Guid.Empty || item.FieldId.HasValue || !string.IsNullOrWhiteSpace(item.ObjectKey)
                : SameType(item.Type, "Field")
                    ? !item.FieldId.HasValue || item.FieldId.Value == Guid.Empty || item.BlockId.HasValue || !string.IsNullOrWhiteSpace(item.ObjectKey)
                    : SameType(item.Type, "List")
                        ? item.BlockId.HasValue || item.FieldId.HasValue || string.IsNullOrWhiteSpace(item.ObjectKey)
                        : true))
            throw new ArgumentException("Duplicated page items must reference valid blocks, fields, or list objects.", nameof(copiedItems));

        var definitionIds = items
            .Where(item => SameType(item.Type, "Block") || SameType(item.Type, "Field"))
            .Select(item => SameType(item.Type, "Block") ? item.BlockId!.Value : item.FieldId!.Value)
            .ToArray();
        var listKeys = items.Where(item => SameType(item.Type, "List"))
            .Select(item => item.ObjectKey!)
            .ToArray();
        if (definitionIds.Distinct().Count() != definitionIds.Length ||
            listKeys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != listKeys.Length)
            throw new ArgumentException("Duplicated page items must reference unique definitions and list objects.", nameof(copiedItems));

        return new DynamicFormTemplatePage(
            newPageId,
            $"{source.Title} (copie)",
            displayOrder,
            items);
    }

    /// <summary>Deletes a page and transfers its items to the adjacent page without changing item identities.</summary>
    public static (IReadOnlyList<DynamicFormTemplatePage> Pages, Guid TargetPageId) DeletePageAndTransferItems(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid pageId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pageId == Guid.Empty)
            throw new ArgumentException("A non-empty page ID is required.", nameof(pageId));

        var ordered = pages.OrderBy(page => page.DisplayOrder).ToList();
        if (ordered.Count <= 1)
            throw new InvalidOperationException("The last page cannot be deleted.");

        var removedIndex = ordered.FindIndex(page => page.Id == pageId);
        if (removedIndex < 0)
            throw new ArgumentException("The page to delete does not exist.", nameof(pageId));

        var removed = ordered[removedIndex];
        ordered.RemoveAt(removedIndex);
        var targetIndex = Math.Min(removedIndex, ordered.Count - 1);
        var target = ordered[targetIndex];
        var mergedItems = target.Items.OrderBy(item => item.DisplayOrder)
            .Concat(removed.Items.OrderBy(item => item.DisplayOrder))
            .Select((item, index) => item with { DisplayOrder = index })
            .ToArray();
        ordered[targetIndex] = target with { Items = mergedItems };
        var normalized = ordered.Select((page, index) => page with { DisplayOrder = index }).ToArray();
        return (normalized, target.Id);
    }

    /// <summary>Removes a block reference from every page and normalizes item order.</summary>
    public static IReadOnlyList<DynamicFormTemplatePage> RemoveBlockReference(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid blockId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (blockId == Guid.Empty)
            throw new ArgumentException("A non-empty block ID is required.", nameof(blockId));

        return pages.Select(page => page with
        {
            Items = page.Items
                .Where(item => !SameType(item.Type, "Block") || item.BlockId != blockId)
                .OrderBy(item => item.DisplayOrder)
                .Select((item, index) => item with { DisplayOrder = index })
                .ToArray()
        }).ToArray();
    }

    /// <summary>Removes a standalone field reference from every page and normalizes item order.</summary>
    public static IReadOnlyList<DynamicFormTemplatePage> RemoveStandaloneFieldReference(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid fieldId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (fieldId == Guid.Empty)
            throw new ArgumentException("A non-empty field ID is required.", nameof(fieldId));

        return pages.Select(page => page with
        {
            Items = page.Items
                .Where(item => !SameType(item.Type, "Field") || item.FieldId != fieldId)
                .OrderBy(item => item.DisplayOrder)
                .Select((item, index) => item with { DisplayOrder = index })
                .ToArray()
        }).ToArray();
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MoveItemWithinPage(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid pageId,
        string sourceType,
        Guid sourceId,
        string targetType,
        Guid targetId,
        bool placeAfter = false,
        string? sourceObjectKey = null,
        string? targetObjectKey = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(sourceType, sourceId, sourceObjectKey) ||
            !IsValidItem(targetType, targetId, targetObjectKey) ||
            pageId == Guid.Empty || SameItem(sourceType, sourceId, sourceObjectKey, targetType, targetId, targetObjectKey))
            return null;

        var pageIndex = pages.ToList().FindIndex(page => page.Id == pageId);
        if (pageIndex < 0) return null;

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => Matches(item, sourceType, sourceId, sourceObjectKey));
        var targetIndex = items.FindIndex(item => Matches(item, targetType, targetId, targetObjectKey));
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            return null;

        var moving = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        if (sourceIndex < targetIndex) targetIndex--;
        if (placeAfter) targetIndex++;

        var insertionIndex = Math.Clamp(targetIndex, 0, items.Count);
        if (insertionIndex == sourceIndex)
            return null;

        items.Insert(insertionIndex, moving);

        var result = pages.ToList();
        result[pageIndex] = page with
        {
            Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        return result;
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MoveItemToEnd(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        string itemType,
        Guid itemId,
        string? objectKey = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(itemType, itemId, objectKey)) return null;

        var pageIndex = pages.ToList().FindIndex(page => page.Items.Any(item => Matches(item, itemType, itemId, objectKey)));
        if (pageIndex < 0) return null;

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => Matches(item, itemType, itemId, objectKey));
        if (sourceIndex < 0 || sourceIndex == items.Count - 1) return null;

        var moving = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        items.Add(moving);
        var result = pages.ToList();
        result[pageIndex] = page with
        {
            Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        return result;
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MoveStandaloneFieldByOffset(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid fieldId,
        int offset)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (fieldId == Guid.Empty || offset == 0) return null;

        var pageIndex = pages.ToList().FindIndex(page =>
            page.Items.Any(item => SameType(item.Type, "Field") && item.FieldId == fieldId));
        if (pageIndex < 0) return null;

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => SameType(item.Type, "Field") && item.FieldId == fieldId);
        if (sourceIndex < 0) return null;

        var targetIndex = Math.Clamp(sourceIndex + offset, 0, items.Count - 1);
        if (targetIndex == sourceIndex) return null;

        var moving = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        items.Insert(targetIndex, moving);
        var result = pages.ToList();
        result[pageIndex] = page with
        {
            Items = items.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        return result;
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MoveItemToPage(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        string itemType,
        Guid itemId,
        Guid targetPageId,
        string? objectKey = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(itemType, itemId, objectKey) || targetPageId == Guid.Empty)
            return null;

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = orderedPages.FindIndex(page => page.Items.Any(item => Matches(item, itemType, itemId, objectKey)));
        var targetIndex = orderedPages.FindIndex(page => page.Id == targetPageId);
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            return null;

        var sourcePage = orderedPages[sourceIndex];
        var targetPage = orderedPages[targetIndex];
        var sourceItems = sourcePage.Items.OrderBy(item => item.DisplayOrder).ToList();
        var itemIndex = sourceItems.FindIndex(item => Matches(item, itemType, itemId, objectKey));
        if (itemIndex < 0 || targetPage.Items.Any(item => Matches(item, itemType, itemId, objectKey)))
            return null;

        var moving = sourceItems[itemIndex];
        sourceItems.RemoveAt(itemIndex);
        var targetItems = targetPage.Items.OrderBy(item => item.DisplayOrder).ToList();
        targetItems.Add(moving);

        orderedPages[sourceIndex] = sourcePage with
        {
            Items = sourceItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        orderedPages[targetIndex] = targetPage with
        {
            Items = targetItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        return NormalizePageOrder(orderedPages);
    }

    /// <summary>
    /// Moves an item to a target page and position as one pure transformation.
    /// A null anchor means append. Source removal and target insertion are returned
    /// together so callers can persist the layout atomically after user confirmation.
    /// </summary>
    public static IReadOnlyList<DynamicFormTemplatePage>? MoveItemToPageAt(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        string itemType,
        Guid itemId,
        Guid targetPageId,
        string? anchorType = null,
        Guid anchorId = default,
        bool placeAfter = false,
        string? objectKey = null,
        string? anchorObjectKey = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(itemType, itemId, objectKey) || targetPageId == Guid.Empty)
            return null;

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourcePageIndex = orderedPages.FindIndex(page =>
            page.Items.Any(item => Matches(item, itemType, itemId, objectKey)));
        var targetPageIndex = orderedPages.FindIndex(page => page.Id == targetPageId);
        if (sourcePageIndex < 0 || targetPageIndex < 0)
            return null;

        if (anchorType is not null &&
            (!IsValidItem(anchorType, anchorId, anchorObjectKey) ||
             SameItem(itemType, itemId, objectKey, anchorType, anchorId, anchorObjectKey)))
            return null;

        var sourcePage = orderedPages[sourcePageIndex];
        var sourceItems = sourcePage.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceItemIndex = sourceItems.FindIndex(item => Matches(item, itemType, itemId, objectKey));
        if (sourceItemIndex < 0) return null;
        var moving = sourceItems[sourceItemIndex];

        if (sourcePageIndex == targetPageIndex)
        {
            if (anchorType is null)
                return MoveItemToEnd(pages, itemType, itemId, objectKey);
            return MoveItemWithinPage(
                pages, targetPageId, itemType, itemId, anchorType, anchorId,
                placeAfter, objectKey, anchorObjectKey);
        }

        sourceItems.RemoveAt(sourceItemIndex);
        var targetPage = orderedPages[targetPageIndex];
        var targetItems = targetPage.Items.OrderBy(item => item.DisplayOrder).ToList();
        if (targetItems.Any(item => Matches(item, itemType, itemId, objectKey)))
            return null;

        var insertionIndex = targetItems.Count;
        if (anchorType is not null)
        {
            insertionIndex = targetItems.FindIndex(item => Matches(item, anchorType, anchorId, anchorObjectKey));
            if (insertionIndex < 0) return null;
            if (placeAfter) insertionIndex++;
        }
        targetItems.Insert(insertionIndex, moving);

        orderedPages[sourcePageIndex] = sourcePage with
        {
            Items = sourceItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        orderedPages[targetPageIndex] = targetPage with
        {
            Items = targetItems.Select((item, index) => item with { DisplayOrder = index }).ToArray()
        };
        return NormalizePageOrder(orderedPages);
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MovePage(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid sourcePageId,
        Guid targetPageId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (sourcePageId == Guid.Empty || targetPageId == Guid.Empty || sourcePageId == targetPageId)
            return null;

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = orderedPages.FindIndex(page => page.Id == sourcePageId);
        var targetIndex = orderedPages.FindIndex(page => page.Id == targetPageId);
        if (sourceIndex < 0 || targetIndex < 0)
            return null;

        var moving = orderedPages[sourceIndex];
        orderedPages.RemoveAt(sourceIndex);
        orderedPages.Insert(targetIndex, moving);
        return NormalizePageOrder(orderedPages);
    }

    public static IReadOnlyList<DynamicFormTemplatePage>? MovePageByOffset(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid pageId,
        int offset)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (pageId == Guid.Empty || offset == 0) return null;

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = orderedPages.FindIndex(page => page.Id == pageId);
        if (sourceIndex < 0) return null;

        var targetIndex = Math.Clamp(sourceIndex + offset, 0, orderedPages.Count - 1);
        if (targetIndex == sourceIndex) return null;

        var moving = orderedPages[sourceIndex];
        orderedPages.RemoveAt(sourceIndex);
        orderedPages.Insert(targetIndex, moving);
        return NormalizePageOrder(orderedPages);
    }

    private static IReadOnlyList<DynamicFormTemplatePage> NormalizePageOrder(
        IReadOnlyList<DynamicFormTemplatePage> pages) =>
        pages.Select((page, index) => page with { DisplayOrder = index }).ToArray();

    private static bool IsValidItem(string type, Guid id) =>
        id != Guid.Empty && (SameType(type, "Block") || SameType(type, "Field"));

    private static bool IsValidItem(string type, Guid id, string? objectKey) =>
        SameType(type, "List")
            ? id == Guid.Empty && !string.IsNullOrWhiteSpace(objectKey)
            : IsValidItem(type, id) && string.IsNullOrWhiteSpace(objectKey);

    private static bool SameItem(
        string sourceType,
        Guid sourceId,
        string? sourceObjectKey,
        string targetType,
        Guid targetId,
        string? targetObjectKey) =>
        SameType(sourceType, targetType) &&
        (SameType(sourceType, "List")
            ? string.Equals(sourceObjectKey, targetObjectKey, StringComparison.OrdinalIgnoreCase)
            : sourceId == targetId);

    private static bool SameType(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id) =>
        SameType(item.Type, type) &&
        (SameType(type, "Block") ? item.BlockId == id : item.FieldId == id);

    private static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id, string? objectKey) =>
        SameType(type, "List")
            ? SameType(item.Type, "List") &&
              !string.IsNullOrWhiteSpace(objectKey) &&
              string.Equals(item.ObjectKey, objectKey, StringComparison.OrdinalIgnoreCase)
            : Matches(item, type, id);
}

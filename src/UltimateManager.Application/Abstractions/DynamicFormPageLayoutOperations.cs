namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Pure transformations for the ordered page layout of a dynamic-form template.
/// Persistence, history and UI notifications deliberately remain outside this type.
/// </summary>
public static class DynamicFormPageLayoutOperations
{
    public static IReadOnlyList<DynamicFormTemplatePage>? MoveItemWithinPage(
        IReadOnlyList<DynamicFormTemplatePage> pages,
        Guid pageId,
        string sourceType,
        Guid sourceId,
        string targetType,
        Guid targetId,
        bool placeAfter = false)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(sourceType, sourceId) || !IsValidItem(targetType, targetId) ||
            pageId == Guid.Empty || (SameType(sourceType, targetType) && sourceId == targetId))
            return null;

        var pageIndex = pages.ToList().FindIndex(page => page.Id == pageId);
        if (pageIndex < 0) return null;

        var page = pages[pageIndex];
        var items = page.Items.OrderBy(item => item.DisplayOrder).ToList();
        var sourceIndex = items.FindIndex(item => Matches(item, sourceType, sourceId));
        var targetIndex = items.FindIndex(item => Matches(item, targetType, targetId));
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            return null;

        var moving = items[sourceIndex];
        items.RemoveAt(sourceIndex);
        if (sourceIndex < targetIndex) targetIndex--;
        if (placeAfter) targetIndex++;
        items.Insert(Math.Clamp(targetIndex, 0, items.Count), moving);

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
        Guid targetPageId)
    {
        ArgumentNullException.ThrowIfNull(pages);
        if (!IsValidItem(itemType, itemId) || targetPageId == Guid.Empty)
            return null;

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToList();
        var sourceIndex = orderedPages.FindIndex(page => page.Items.Any(item => Matches(item, itemType, itemId)));
        var targetIndex = orderedPages.FindIndex(page => page.Id == targetPageId);
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex)
            return null;

        var sourcePage = orderedPages[sourceIndex];
        var targetPage = orderedPages[targetIndex];
        var sourceItems = sourcePage.Items.OrderBy(item => item.DisplayOrder).ToList();
        var itemIndex = sourceItems.FindIndex(item => Matches(item, itemType, itemId));
        if (itemIndex < 0 || targetPage.Items.Any(item => Matches(item, itemType, itemId)))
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

    private static bool SameType(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool Matches(DynamicFormTemplatePageItem item, string type, Guid id) =>
        SameType(item.Type, type) &&
        (SameType(type, "Block") ? item.BlockId == id : item.FieldId == id);
}

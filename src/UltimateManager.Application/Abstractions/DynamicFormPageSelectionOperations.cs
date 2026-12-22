namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Normalized page collection and a selection guaranteed to reference that collection.
/// </summary>
public sealed record DynamicFormPageSelectionState(
    IReadOnlyList<DynamicFormTemplatePage> Pages,
    Guid SelectedPageId);

/// <summary>
/// Pure page ordering and selection normalization shared by dynamic-form presentation flows.
/// </summary>
public static class DynamicFormPageSelectionOperations
{
    public static DynamicFormPageSelectionState Normalize(
        IEnumerable<DynamicFormTemplatePage> pages,
        Guid requestedPageId)
    {
        ArgumentNullException.ThrowIfNull(pages);

        var normalizedPages = pages
            .OrderBy(page => page.DisplayOrder)
            .Select((page, index) => page with { DisplayOrder = index })
            .ToArray();

        var selectedPageId = normalizedPages.Any(page => page.Id == requestedPageId)
            ? requestedPageId
            : normalizedPages.FirstOrDefault()?.Id ?? Guid.Empty;

        return new DynamicFormPageSelectionState(
            Array.AsReadOnly(normalizedPages),
            selectedPageId);
    }
}

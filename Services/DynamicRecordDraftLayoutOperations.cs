using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>Builds the initial page layout for a new dynamic-record draft.</summary>
internal static class DynamicRecordDraftLayoutOperations
{
    internal static IReadOnlyList<DynamicFormTemplatePage> CreateInitialPages(
        IEnumerable<DynamicFormTemplatePage> pages,
        IEnumerable<Guid> blockIds,
        IEnumerable<Guid> standaloneFieldIds,
        Func<Guid>? createPageId = null)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(blockIds);
        ArgumentNullException.ThrowIfNull(standaloneFieldIds);

        var result = pages.OrderBy(page => page.DisplayOrder).ToList();
        if (result.Count == 0)
        {
            result.Add(new DynamicFormTemplatePage(
                (createPageId ?? Guid.NewGuid)(), "Général", 0, []));
        }

        if (!result.Any(page => page.Items.Count > 0))
        {
            var orderedBlockIds = blockIds.ToArray();
            var blockItems = orderedBlockIds.Select((id, index) =>
                new DynamicFormTemplatePageItem("Block", id, null, index));
            var fieldItems = standaloneFieldIds.Select((id, index) =>
                new DynamicFormTemplatePageItem("Field", null, id, orderedBlockIds.Length + index));
            result[0] = result[0] with { Items = blockItems.Concat(fieldItems).ToArray() };
        }

        return result;
    }
}

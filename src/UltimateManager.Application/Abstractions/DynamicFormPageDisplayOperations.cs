namespace UltimateManager.Application.Abstractions;

/// <summary>A stable reference to a block, standalone field, or reusable list object in page display order.</summary>
public readonly record struct DynamicFormPageDisplayItemReference(string Type, Guid DefinitionId, string? ObjectKey = null);

/// <summary>Resolves the visible page elements while preserving their configured order.</summary>
public static class DynamicFormPageDisplayOperations
{
    public static IReadOnlyList<DynamicFormPageDisplayItemReference> Resolve(
        IEnumerable<DynamicFormTemplatePage> pages,
        Guid selectedPageId,
        IEnumerable<Guid> blockDefinitionIds,
        IEnumerable<Guid> standaloneFieldDefinitionIds)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(blockDefinitionIds);
        ArgumentNullException.ThrowIfNull(standaloneFieldDefinitionIds);

        var orderedPages = pages.OrderBy(page => page.DisplayOrder).ToArray();
        var blocks = blockDefinitionIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        var fields = standaloneFieldDefinitionIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        var page = orderedPages.FirstOrDefault(item => item.Id == selectedPageId);

        if (page is null)
        {
            return blocks.Select(id => new DynamicFormPageDisplayItemReference("Block", id))
                .Concat(fields.Select(id => new DynamicFormPageDisplayItemReference("Field", id)))
                .Concat(orderedPages.SelectMany(item => item.Items)
                    .Where(item => SameType(item.Type, "List") && !string.IsNullOrWhiteSpace(item.ObjectKey))
                    .Select(item => new DynamicFormPageDisplayItemReference("List", Guid.Empty, item.ObjectKey)))
                .ToArray();
        }

        var knownBlocks = blocks.ToHashSet();
        var knownFields = fields.ToHashSet();
        var placedBlocks = orderedPages.SelectMany(item => item.Items)
            .Where(item => SameType(item.Type, "Block") && item.BlockId.HasValue)
            .Select(item => item.BlockId!.Value).ToHashSet();
        var placedFields = orderedPages.SelectMany(item => item.Items)
            .Where(item => SameType(item.Type, "Field") && item.FieldId.HasValue)
            .Select(item => item.FieldId!.Value).ToHashSet();

        var result = new List<DynamicFormPageDisplayItemReference>();
        var seenBlocks = new HashSet<Guid>();
        var seenFields = new HashSet<Guid>();
        var seenLists = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in page.Items.OrderBy(item => item.DisplayOrder))
        {
            if (SameType(item.Type, "Block") && item.BlockId is Guid blockId &&
                knownBlocks.Contains(blockId) && seenBlocks.Add(blockId))
                result.Add(new DynamicFormPageDisplayItemReference("Block", blockId));
            else if (SameType(item.Type, "Field") && item.FieldId is Guid fieldId &&
                     knownFields.Contains(fieldId) && seenFields.Add(fieldId))
                result.Add(new DynamicFormPageDisplayItemReference("Field", fieldId));
            else if (SameType(item.Type, "List") && !string.IsNullOrWhiteSpace(item.ObjectKey) &&
                     seenLists.Add(item.ObjectKey))
                result.Add(new DynamicFormPageDisplayItemReference("List", Guid.Empty, item.ObjectKey));
        }

        foreach (var blockId in blocks.Where(id => !placedBlocks.Contains(id) && seenBlocks.Add(id)))
            result.Add(new DynamicFormPageDisplayItemReference("Block", blockId));
        foreach (var fieldId in fields.Where(id => !placedFields.Contains(id) && seenFields.Add(id)))
            result.Add(new DynamicFormPageDisplayItemReference("Field", fieldId));

        return result;
    }

    private static bool SameType(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}

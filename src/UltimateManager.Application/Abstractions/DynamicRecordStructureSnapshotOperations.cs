namespace UltimateManager.Application.Abstractions;

public readonly record struct DynamicRecordSnapshotFieldDefinition(Guid Id, int DisplayOrder);

public sealed record DynamicRecordSnapshotBlockDefinition(
    Guid Id, string Name, int DisplayOrder, IReadOnlyList<DynamicRecordSnapshotFieldDefinition> Fields);

public readonly record struct DynamicRecordSnapshotField(Guid Id, string? SerializedValue);

public sealed record DynamicRecordSnapshotBlock(
    Guid Id, string Name, bool IsUnlocked, IReadOnlyList<DynamicRecordSnapshotField> Fields);

public sealed record DynamicRecordSnapshotRestorePlan(
    IReadOnlyList<DynamicRecordSnapshotBlock> Blocks,
    IReadOnlyList<DynamicRecordSnapshotField> StandaloneFields,
    Guid SelectedPageId);

/// <summary>Pure projection of a dynamic-form snapshot into an ordered UI-independent restore plan.</summary>
public static class DynamicRecordStructureSnapshotOperations
{
    public static Guid ResolveSelectedPageId(IEnumerable<Guid> pageIds, Guid requestedPageId)
    {
        ArgumentNullException.ThrowIfNull(pageIds);
        var orderedPageIds = pageIds as IReadOnlyList<Guid> ?? pageIds.ToArray();
        if (orderedPageIds.Contains(requestedPageId))
            return requestedPageId;

        return orderedPageIds.Count > 0 ? orderedPageIds[0] : Guid.Empty;
    }

    public static DynamicRecordSnapshotRestorePlan CreateRestorePlan(
        IEnumerable<DynamicRecordSnapshotBlockDefinition> blocks,
        IEnumerable<DynamicRecordSnapshotFieldDefinition> standaloneFields,
        IReadOnlyDictionary<Guid, string> values,
        IReadOnlySet<Guid> unlockedBlockIds,
        IEnumerable<Guid> pageIds,
        Guid requestedPageId)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(standaloneFields);
        ArgumentNullException.ThrowIfNull(values);
        ArgumentNullException.ThrowIfNull(unlockedBlockIds);
        ArgumentNullException.ThrowIfNull(pageIds);

        var orderedBlocks = blocks
            .OrderBy(block => block.DisplayOrder)
            .Select(block => new DynamicRecordSnapshotBlock(
                block.Id,
                block.Name,
                unlockedBlockIds.Contains(block.Id),
                block.Fields
                    .OrderBy(field => field.DisplayOrder)
                    .Select(field => new DynamicRecordSnapshotField(field.Id, values.GetValueOrDefault(field.Id)))
                    .ToArray()))
            .ToArray();
        var orderedStandaloneFields = standaloneFields
            .OrderBy(field => field.DisplayOrder)
            .Select(field => new DynamicRecordSnapshotField(field.Id, values.GetValueOrDefault(field.Id)))
            .ToArray();
        var selectedPageId = ResolveSelectedPageId(pageIds, requestedPageId);

        return new DynamicRecordSnapshotRestorePlan(orderedBlocks, orderedStandaloneFields, selectedPageId);
    }
}

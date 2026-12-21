namespace UltimateManager.Application.Abstractions;

public readonly record struct DynamicRecordDraftFieldValue(Guid Id, bool IsMeetings, string SerializedValue);

/// <summary>Pure projection of dynamic draft fields into their persisted-value snapshot.</summary>
public static class DynamicRecordDraftValueOperations
{
    public static IReadOnlyDictionary<Guid, string> Capture(IEnumerable<DynamicRecordDraftFieldValue> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return fields
            .Where(field => !field.IsMeetings)
            .ToDictionary(field => field.Id, field => field.SerializedValue);
    }
}
/// <summary>Pure decisions used when restoring a dynamic-form structure snapshot.</summary>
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
}

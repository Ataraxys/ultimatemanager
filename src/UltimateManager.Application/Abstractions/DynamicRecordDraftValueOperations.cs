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

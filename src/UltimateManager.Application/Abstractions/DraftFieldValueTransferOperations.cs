using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

public readonly record struct DraftFieldKey(FieldType Type, string Label);
public readonly record struct DraftFieldValue(FieldType Type, string? Label, string SerializedValue);
public readonly record struct DraftFieldDefinitionKey(Guid Id, FieldType Type, string? Label);

/// <summary>Pure matching rules for carrying values between draft template definitions.</summary>
public static class DraftFieldValueTransferOperations
{
    public static void MergeUniqueValues(IDictionary<DraftFieldKey, string> savedValues, IEnumerable<DraftFieldValue> currentFields)
    {
        ArgumentNullException.ThrowIfNull(savedValues);
        ArgumentNullException.ThrowIfNull(currentFields);
        var groups = currentFields
            .Select(field => (Key: CreateKey(field.Type, field.Label), field.SerializedValue))
            .Where(item => item.Key.Label.Length > 0)
            .GroupBy(item => item.Key);
        foreach (var group in groups)
        {
            if (group.Count() == 1) savedValues[group.Key] = group.Single().SerializedValue;
            else savedValues.Remove(group.Key);
        }
    }

    public static IReadOnlyDictionary<Guid, DraftFieldKey> GetUniqueTargetKeys(IEnumerable<DraftFieldDefinitionKey> targetFields)
    {
        ArgumentNullException.ThrowIfNull(targetFields);
        return targetFields
            .Select(field => (field.Id, Key: CreateKey(field.Type, field.Label)))
            .Where(item => item.Id != Guid.Empty && item.Key.Label.Length > 0)
            .GroupBy(item => item.Key)
            .Where(group => group.Count() == 1)
            .Select(group => group.Single())
            .ToDictionary(item => item.Id, item => item.Key);
    }

    private static DraftFieldKey CreateKey(FieldType type, string? label) =>
        new(type, string.IsNullOrWhiteSpace(label) ? string.Empty : label.Trim().ToUpperInvariant());
}

namespace UltimateManager.Application.Abstractions;

public readonly record struct DraftFieldValue(Guid FieldDefinitionId, string SerializedValue);

/// <summary>
/// Carries draft values only when the exact same stable field definition survives
/// a structure edit. Labels and field types are presentation/schema metadata and
/// are never used as identity or as a fallback matching key.
/// </summary>
public static class DraftFieldValueTransferOperations
{
    public static void MergeUniqueValues(
        IDictionary<Guid, string> savedValues,
        IEnumerable<DraftFieldValue> currentFields)
    {
        ArgumentNullException.ThrowIfNull(savedValues);
        ArgumentNullException.ThrowIfNull(currentFields);

        foreach (var field in currentFields)
        {
            if (field.FieldDefinitionId == Guid.Empty)
                continue;
            savedValues[field.FieldDefinitionId] = field.SerializedValue;
        }
    }

    public static IReadOnlySet<Guid> GetUniqueTargetIds(IEnumerable<Guid> targetFieldIds)
    {
        ArgumentNullException.ThrowIfNull(targetFieldIds);
        var ids = targetFieldIds.Where(id => id != Guid.Empty).ToArray();
        if (ids.Length != ids.Distinct().Count())
            throw new InvalidOperationException("Le modèle contient des identifiants de champ dupliqués.");
        return ids.ToHashSet();
    }
}

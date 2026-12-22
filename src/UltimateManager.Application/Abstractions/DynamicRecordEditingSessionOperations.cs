using System.Collections.ObjectModel;

namespace UltimateManager.Application.Abstractions;

public readonly record struct DynamicRecordEditingField(Guid Id, bool IsMeetings, string SerializedValue);

public sealed record DynamicRecordEditingSession(
    IReadOnlyDictionary<Guid, string> InitialValues,
    IReadOnlySet<Guid> EditableFieldIds);

/// <summary>
/// Creates a detached editing-session snapshot so ViewModels only apply observable state.
/// Meeting fields remain in the rollback snapshot, matching the existing editor contract.
/// </summary>
public static class DynamicRecordEditingSessionOperations
{
    public static DynamicRecordEditingSession Create(
        IEnumerable<DynamicRecordEditingField> fields,
        Guid? selectedFieldId = null)
    {
        ArgumentNullException.ThrowIfNull(fields);
        var snapshot = fields.ToArray();
        if (snapshot.Any(field => field.Id == Guid.Empty))
            throw new ArgumentException("Dynamic field identifiers cannot be empty.", nameof(fields));
        if (snapshot.Select(field => field.Id).Distinct().Count() != snapshot.Length)
            throw new ArgumentException("Dynamic field identifiers must be unique.", nameof(fields));
        if (selectedFieldId is Guid requested &&
            (requested == Guid.Empty || snapshot.All(field => field.Id != requested)))
            throw new InvalidOperationException("The selected field does not belong to this editing session.");

        var initialValues = snapshot.ToDictionary(field => field.Id, field => field.SerializedValue);
        var editableFieldIds = selectedFieldId is Guid selected
            ? new HashSet<Guid> { selected }
            : snapshot.Select(field => field.Id).ToHashSet();

        return new DynamicRecordEditingSession(
            new ReadOnlyDictionary<Guid, string>(initialValues),
            editableFieldIds);
    }
}

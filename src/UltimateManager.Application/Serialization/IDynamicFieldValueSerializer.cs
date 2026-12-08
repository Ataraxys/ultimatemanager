using UltimateManager.Domain.DynamicForms;

namespace UltimateManager.Application.Serialization;

/// <summary>
/// Defines the stable serialization contract for dynamic field values.
/// Implementations must preserve compatibility with previously persisted JSON payloads.
/// </summary>
public interface IDynamicFieldValueSerializer
{
    string Serialize<T>(T value);
    T? Deserialize<T>(string? value);
    string DeserializeTextValue(string? value);
    string Serialize(FieldType fieldType, object? value);
}

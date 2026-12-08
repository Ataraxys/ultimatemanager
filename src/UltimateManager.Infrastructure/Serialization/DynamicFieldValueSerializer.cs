using System.Text.Json;
using UltimateManager.Application.Serialization;
using UltimateManager.Domain.DynamicForms;
using UltimateManager.Domain.ValueObjects;

namespace UltimateManager.Infrastructure.Serialization;

/// <summary>
/// JSON adapter for dynamic domain values. Persisted property names and payload
/// shapes are compatibility contracts; changes require a versioned migration.
/// </summary>
public sealed class DynamicFieldValueSerializer : IDynamicFieldValueSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string Serialize<T>(T value) => JsonSerializer.Serialize(value, Options);

    public T? Deserialize<T>(string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? default
            : JsonSerializer.Deserialize<T>(value, Options);
    }

    public string DeserializeTextValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.String)
            {
                return root.GetString() ?? string.Empty;
            }

            if (root.ValueKind == JsonValueKind.Object)
            {
                var textProperty = root.EnumerateObject()
                    .FirstOrDefault(property => string.Equals(property.Name, nameof(TextValue.Text), StringComparison.OrdinalIgnoreCase));
                return textProperty.Value.ValueKind switch
                {
                    JsonValueKind.String => textProperty.Value.GetString() ?? string.Empty,
                    JsonValueKind.Null => string.Empty,
                    _ => value
                };
            }

            return root.ValueKind == JsonValueKind.Null ? string.Empty : value;
        }
        catch (JsonException)
        {
            // Compatibility with legacy values stored as plain text.
            return value;
        }
    }

    public string Serialize(FieldType fieldType, object? value) => fieldType switch
    {
        FieldType.ShortText or FieldType.LongText or FieldType.Email or FieldType.Url => Serialize(value switch
        {
            TextValue textValue => textValue,
            string text => new TextValue { Text = text },
            _ => new TextValue()
        }),
        FieldType.Address => Serialize(value as AddressValue),
        FieldType.Phone => Serialize(value as PhoneNumberValue),
        FieldType.GeoPoint => Serialize(value as GeoPointValue),
        FieldType.Comment => Serialize(value as CommentValue),
        FieldType.Document => Serialize(value as DocumentValue),
        _ => Serialize(value)
    };
}

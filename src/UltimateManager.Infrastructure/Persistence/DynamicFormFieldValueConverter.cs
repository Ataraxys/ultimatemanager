using System.Globalization;
using System.Text.Json;
using UltimateManager.Domain.ValueObjects;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Converts persisted dynamic-field values when a field's type changes.
/// This class is deliberately pure: it performs no database or UI operations.
/// </summary>
internal static class DynamicFormFieldValueConverter
{
    internal static string Convert(FieldType sourceType, FieldType targetType, string? json)
    {
        if (string.IsNullOrWhiteSpace(json) ||
            targetType is FieldType.Meetings or FieldType.AgendaHistory ||
            sourceType is FieldType.Meetings or FieldType.AgendaHistory)
            return string.Empty;

        if (sourceType == FieldType.Address && targetType == FieldType.GeoPoint)
        {
            try
            {
                using var addressDocument = JsonDocument.Parse(json);
                if (addressDocument.RootElement.ValueKind != JsonValueKind.Object)
                    return string.Empty;
                var location = addressDocument.RootElement.EnumerateObject()
                    .FirstOrDefault(property => string.Equals(property.Name, "Location", StringComparison.OrdinalIgnoreCase));
                if (location.Value.ValueKind == JsonValueKind.Object)
                {
                    var point = JsonSerializer.Deserialize<GeoPointValue>(location.Value.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
                    return point is null ? string.Empty : JsonSerializer.Serialize(point, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                }
            }
            catch (JsonException) { }
            return string.Empty;
        }

        if (sourceType == FieldType.GeoPoint && targetType == FieldType.Address)
        {
            try
            {
                var point = JsonSerializer.Deserialize<GeoPointValue>(json, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                return point is null ? string.Empty : JsonSerializer.Serialize(new AddressValue { Location = point }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
            }
            catch (JsonException) { return string.Empty; }
        }

        string text;
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.String)
                text = root.GetString() ?? string.Empty;
            else if (root.ValueKind == JsonValueKind.Number)
                text = root.GetRawText();
            else if (root.ValueKind is JsonValueKind.True or JsonValueKind.False)
                text = root.GetBoolean() ? "true" : "false";
            else if (root.ValueKind == JsonValueKind.Object)
            {
                string Read(string name)
                {
                    foreach (var property in root.EnumerateObject())
                        if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                            return property.Value.ValueKind == JsonValueKind.String
                                ? property.Value.GetString() ?? string.Empty
                                : property.Value.ValueKind == JsonValueKind.Number ? property.Value.GetRawText() : string.Empty;
                    return string.Empty;
                }

                text = sourceType switch
                {
                    FieldType.Phone => string.Join(" ", new[] { Read("CountryCode"), Read("Number") }.Where(item => !string.IsNullOrWhiteSpace(item))),
                    FieldType.Address => Read("Address"),
                    FieldType.GeoPoint => string.Join(", ", new[] { Read("Latitude"), Read("Longitude") }.Where(item => !string.IsNullOrWhiteSpace(item))),
                    FieldType.Comment => Read("Text"),
                    FieldType.Document => Read("FilePath"),
                    _ => Read("Text")
                };
            }
            else
                text = string.Empty;
        }
        catch (JsonException)
        {
            text = json;
        }

        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        return targetType switch
        {
            FieldType.ShortText or FieldType.LongText or FieldType.Number or FieldType.Email or FieldType.Url or FieldType.Dropdown =>
                JsonSerializer.Serialize(text, options),
            FieldType.Comment => JsonSerializer.Serialize(new CommentValue { Text = text }, options),
            FieldType.Phone => JsonSerializer.Serialize(new PhoneNumberValue { Number = text }, options),
            FieldType.Address => JsonSerializer.Serialize(new AddressValue { Address = text }, options),
            FieldType.GeoPoint => TryParseGeoPoint(text, out var point)
                ? JsonSerializer.Serialize(point, options)
                : string.Empty,
            FieldType.Document => JsonSerializer.Serialize(new DocumentValue
            {
                FilePath = text,
                FileName = Path.GetFileName(text)
            }, options),
            FieldType.Date => DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var date)
                ? JsonSerializer.Serialize(date)
                : string.Empty,
            FieldType.Checkbox => JsonSerializer.Serialize(
                bool.TryParse(text, out var boolean) ? boolean :
                string.Equals(text, "Oui", StringComparison.OrdinalIgnoreCase)),
            _ => JsonSerializer.Serialize(text, options)
        };
    }

    private static bool TryParseGeoPoint(string text, out GeoPointValue point)
    {
        point = new GeoPointValue();
        var parts = text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 ||
            !double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var latitude) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var longitude) ||
            latitude is < -90 or > 90 || longitude is < -180 or > 180)
            return false;

        point = new GeoPointValue { Latitude = latitude, Longitude = longitude };
        return true;
    }
}

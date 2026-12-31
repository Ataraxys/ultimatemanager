namespace UltimateManager.Views;

/// <summary>
/// Parses the portable text payload used when a platform omits custom drag properties.
/// The payload kind is validated before reading its identifier, preventing a page ID
/// from being mistaken for a block or field ID.
/// </summary>
internal static class DragPayloadParser
{
    public static bool TryGetGuid(
        string? dragText,
        string key,
        bool hasCustomProperty,
        string? customPropertyValue,
        out Guid value)
    {
        value = Guid.Empty;
        var hasPayload = TryGetGuid(dragText, key, out var payloadValue);

        if (!hasCustomProperty)
        {
            value = payloadValue;
            return hasPayload;
        }

        if (!Guid.TryParse(customPropertyValue, out var propertyValue) ||
            (key != "client-field-block-id" && propertyValue == Guid.Empty))
            return false;

        if (!string.IsNullOrWhiteSpace(dragText) &&
            (!hasPayload || payloadValue != propertyValue))
            return false;

        value = propertyValue;
        return true;
    }

    public static bool TryGetString(string? dragText, string key, out string value)
    {
        value = string.Empty;
        var parts = (dragText ?? string.Empty).Split('|');
        if (key != "client-list-key" ||
            parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal) ||
            !string.Equals(parts[1], "list", StringComparison.Ordinal))
            return false;

        value = string.Join("|", parts.Skip(2));
        return !string.IsNullOrWhiteSpace(value);
    }

    public static bool TryGetGuid(string? dragText, string key, out Guid value)
    {
        value = Guid.Empty;
        var parts = (dragText ?? string.Empty).Split('|');
        if (parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal))
            return false;

        var (expectedKind, index) = key switch
        {
            "client-block-id" => ("block", 2),
            "client-field-id" => ("field", 2),
            "client-page-id" => ("page", 2),
            "client-field-block-id" => ("field", 3),
            _ => (string.Empty, -1)
        };

        if (index < 0 ||
            !string.Equals(parts[1], expectedKind, StringComparison.Ordinal) ||
            index >= parts.Length ||
            !Guid.TryParse(parts[index], out value))
            return false;

        return key == "client-field-block-id" || value != Guid.Empty;
    }
    public static bool TryGetString(
        string? dragText,
        string key,
        bool hasCustomProperty,
        string? customPropertyValue,
        out string value)
    {
        value = string.Empty;
        var hasPayload = TryGetString(dragText, key, out var payloadValue);

        if (!hasCustomProperty)
        {
            value = payloadValue;
            return hasPayload;
        }

        if (key != "client-list-key" || string.IsNullOrWhiteSpace(customPropertyValue))
            return false;

        if (!string.IsNullOrWhiteSpace(dragText) &&
            (!hasPayload || !string.Equals(payloadValue, customPropertyValue, StringComparison.OrdinalIgnoreCase)))
            return false;

        value = customPropertyValue;
        return true;
    }

    public static bool TryGetPalette(
        string? dragText,
        bool hasKindProperty,
        string? kindProperty,
        bool hasFieldTypeProperty,
        string? fieldTypeProperty,
        bool hasLabelProperty,
        string? labelProperty,
        out string kind,
        out string fieldType,
        out string label)
    {
        kind = string.Empty;
        fieldType = string.Empty;
        label = string.Empty;

        var hasText = !string.IsNullOrWhiteSpace(dragText);
        var hasPayload = TryGetPalette(dragText, out var payloadKind, out var payloadType, out var payloadLabel);
        if (hasText && !hasPayload)
            return false;

        if (hasKindProperty)
        {
            kind = kindProperty ?? string.Empty;
            if (string.IsNullOrWhiteSpace(kind) ||
                (hasPayload && !string.Equals(kind, payloadKind, StringComparison.Ordinal)))
            {
                kind = string.Empty;
                return false;
            }
        }
        else if (hasPayload)
        {
            kind = payloadKind;
        }
        else
        {
            return false;
        }

        if (string.Equals(kind, "block", StringComparison.Ordinal))
        {
            if ((hasFieldTypeProperty && !string.IsNullOrWhiteSpace(fieldTypeProperty)) ||
                (hasLabelProperty && !string.IsNullOrEmpty(labelProperty)) ||
                (hasPayload && payloadKind != "block"))
            {
                kind = string.Empty;
                return false;
            }

            return true;
        }

        if (!string.Equals(kind, "field", StringComparison.Ordinal))
        {
            kind = string.Empty;
            return false;
        }

        fieldType = hasFieldTypeProperty ? fieldTypeProperty ?? string.Empty : payloadType;
        label = hasLabelProperty ? labelProperty ?? string.Empty : payloadLabel;
        if (string.IsNullOrWhiteSpace(fieldType) ||
            (!hasPayload && (!hasFieldTypeProperty || !hasLabelProperty)) ||
            (hasPayload &&
             (!string.Equals(fieldType, payloadType, StringComparison.OrdinalIgnoreCase) ||
              !string.Equals(label, payloadLabel, StringComparison.Ordinal))))
        {
            kind = string.Empty;
            fieldType = string.Empty;
            label = string.Empty;
            return false;
        }

        return true;
    }

    public static bool TryGetPalette(
        string? dragText,
        out string kind,
        out string fieldType,
        out string label)
    {
        kind = string.Empty;
        fieldType = string.Empty;
        label = string.Empty;

        var parts = (dragText ?? string.Empty).Split('|');
        if (parts.Length < 3 ||
            !string.Equals(parts[0], "UltimateManager", StringComparison.Ordinal) ||
            !string.Equals(parts[1], "palette", StringComparison.Ordinal))
            return false;

        kind = parts[2];
        if (string.Equals(kind, "block", StringComparison.Ordinal))
            return parts.Length == 3;

        if (!string.Equals(kind, "field", StringComparison.Ordinal) || parts.Length != 5 ||
            string.IsNullOrWhiteSpace(parts[3]))
        {
            kind = string.Empty;
            return false;
        }

        fieldType = parts[3];
        try
        {
            label = Uri.UnescapeDataString(parts[4]);
            return true;
        }
        catch (UriFormatException)
        {
            kind = string.Empty;
            fieldType = string.Empty;
            label = string.Empty;
            return false;
        }
    }

}

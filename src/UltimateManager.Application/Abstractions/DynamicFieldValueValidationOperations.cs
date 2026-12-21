using System.Globalization;
using System.Net.Mail;
using UltimateManager.Domain.Enums;

namespace UltimateManager.Application.Abstractions;

public readonly record struct DynamicFieldValidationInput(
    FieldType FieldType,
    string? Label,
    string? Value,
    IReadOnlyList<string>? Options = null);

/// <summary>Pure validation rules for values entered in dynamic form fields.</summary>
public static class DynamicFieldValueValidationOperations
{
    public static string Validate(IEnumerable<DynamicFieldValidationInput> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        foreach (var field in fields)
        {
            var value = field.Value?.Trim() ?? string.Empty;
            if (field.FieldType == FieldType.Number && value.Length > 0 &&
                !decimal.TryParse(value, NumberStyles.Number, CultureInfo.CurrentCulture, out _) &&
                !decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out _))
                return $"Le champ « {field.Label} » doit contenir un nombre valide.";

            if (field.FieldType == FieldType.Email && value.Length > 0)
            {
                try { _ = new MailAddress(value); }
                catch (FormatException) { return $"L’adresse email du champ « {field.Label} » est invalide."; }
            }

            if (field.FieldType == FieldType.Url && value.Length > 0)
            {
                var urlToValidate = value.Contains("://", StringComparison.Ordinal) ? value : $"https://{value}";
                if (!Uri.TryCreate(urlToValidate, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    return $"L’URL du champ « {field.Label} » est invalide.";
            }

            if (field.FieldType == FieldType.Dropdown && value.Length > 0 &&
                !(field.Options ?? []).Contains(value, StringComparer.OrdinalIgnoreCase))
                return $"La valeur du champ « {field.Label} » ne figure plus dans ses options.";
        }

        return string.Empty;
    }
}

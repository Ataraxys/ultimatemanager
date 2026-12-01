namespace UltimateManager.Models.DynamicForms;

public sealed class TextValue
{
    public string Text { get; set; } = string.Empty;

    public string ToDisplayString() => Text;
}

public sealed class AddressValue
{
    // Format canonique utilisé par l'interface : adresse complète dans un seul champ.
    public string Address { get; set; } = string.Empty;

    public GeoPointValue? Location { get; set; }

    // Propriétés historiques conservées pour lire les valeurs SQLite déjà enregistrées.
    // Les nouvelles écritures utilisent uniquement Address et Location.
    public string Street { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;

    public string ToDisplayString()
    {
        if (!string.IsNullOrWhiteSpace(Address))
        {
            return Address;
        }

        var legacyStreet = Street;
        var suffix = string.Join(", ", new[] { PostalCode, City, Country }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        if (!string.IsNullOrWhiteSpace(suffix))
        {
            var fullSuffix = ", " + suffix;
            if (legacyStreet.EndsWith(fullSuffix, StringComparison.OrdinalIgnoreCase))
            {
                legacyStreet = legacyStreet[..^fullSuffix.Length];
            }
        }

        var numberPrefix = string.IsNullOrWhiteSpace(Number) ? string.Empty : Number + " ";
        if (!string.IsNullOrWhiteSpace(numberPrefix) &&
            legacyStreet.StartsWith(numberPrefix, StringComparison.OrdinalIgnoreCase))
        {
            legacyStreet = legacyStreet[numberPrefix.Length..];
        }

        var street = string.Join(" ", new[] { Number, legacyStreet }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        return string.Join(", ", new[] { street, PostalCode, City, Country }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
    }
}

public sealed class PhoneNumberValue
{
    public string CountryCode { get; set; } = string.Empty;
    public string Number { get; set; } = string.Empty;
    public bool IsPrimary { get; set; }
}

public sealed class GeoPointValue
{
    public double Latitude { get; set; }
    public double Longitude { get; set; }
}

public sealed class CommentValue
{
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class DocumentValue
{
    public string FileName { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string? ContentType { get; set; }
}

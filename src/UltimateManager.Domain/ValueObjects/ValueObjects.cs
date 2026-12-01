namespace UltimateManager.Domain.ValueObjects;

// These value objects intentionally preserve their persisted property names and
// JSON shape. Do not rename properties without a versioned data migration.
public sealed class TextValue
{
    public string Text { get; set; } = string.Empty;

    public string ToDisplayString() => Text;
}

public sealed class AddressValue
{
    public string Address { get; set; } = string.Empty;
    public GeoPointValue? Location { get; set; }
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

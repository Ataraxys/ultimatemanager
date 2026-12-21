namespace UltimateManager.Application.Abstractions;

/// <summary>Pure normalization and parsing rules for the contact editor's location inputs.</summary>
public static class ClientLocationInputOperations
{
    public static string NormalizeAddress(string? address) =>
        string.IsNullOrWhiteSpace(address)
            ? string.Empty
            : string.Join(", ", address.Split(
                ['\r', '\n'],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>Parses a latitude and rejects non-finite or out-of-range values.</summary>
    public static bool TryParseLatitude(string? value, out double? coordinate) =>
        TryParseBoundedCoordinate(value, -90d, 90d, out coordinate);

    /// <summary>Parses a longitude and rejects non-finite or out-of-range values.</summary>
    public static bool TryParseLongitude(string? value, out double? coordinate) =>
        TryParseBoundedCoordinate(value, -180d, 180d, out coordinate);

    /// <summary>Parses an optional GPS pair; either both coordinates are absent or both are valid.</summary>
    public static bool TryParseCoordinatePair(
        string? latitude,
        string? longitude,
        out double? parsedLatitude,
        out double? parsedLongitude)
    {
        if (!TryParseLatitude(latitude, out parsedLatitude) ||
            !TryParseLongitude(longitude, out parsedLongitude) ||
            parsedLatitude.HasValue != parsedLongitude.HasValue)
        {
            parsedLatitude = null;
            parsedLongitude = null;
            return false;
        }

        return true;
    }

    private static bool TryParseBoundedCoordinate(
        string? value,
        double minimum,
        double maximum,
        out double? coordinate)
    {
        if (!TryParseCoordinate(value, out coordinate))
            return false;

        if (!coordinate.HasValue)
            return true;

        if (double.IsFinite(coordinate.Value) &&
            coordinate.Value >= minimum &&
            coordinate.Value <= maximum)
            return true;

        coordinate = null;
        return false;
    }

    /// <summary>
    /// Parses the invariant decimal representation used by the editor.
    /// Empty input is a valid absent coordinate; malformed input is rejected.
    /// </summary>
    public static bool TryParseCoordinate(string? value, out double? coordinate)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            coordinate = null;
            return true;
        }

        if (double.TryParse(
            value,
            System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture,
            out var parsed))
        {
            coordinate = parsed;
            return true;
        }

        coordinate = null;
        return false;
    }
}

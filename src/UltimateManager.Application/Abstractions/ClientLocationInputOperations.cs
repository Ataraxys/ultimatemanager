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

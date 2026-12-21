namespace UltimateManager.Application.Abstractions;

/// <summary>Pure parsing rules for the contact editor's legacy and current tag representations.</summary>
public static class ClientTagInputOperations
{
    /// <summary>
    /// Reads JSON arrays or legacy delimited text, trims entries and removes duplicates
    /// without changing the first occurrence's spelling or order.
    /// </summary>
    public static IReadOnlyList<string> ParseTags(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return [];

        if (value.TrimStart().StartsWith("[", StringComparison.Ordinal))
        {
            try
            {
                var tags = System.Text.Json.JsonSerializer.Deserialize<List<string?>>(value);
                if (tags is not null)
                    return Normalize(tags);
            }
            catch (System.Text.Json.JsonException)
            {
                // Preserve the historical fallback for malformed JSON-looking legacy text.
            }
        }

        return Normalize(value.Split(
            [',', ';', '\\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    private static IReadOnlyList<string> Normalize(IEnumerable<string?> tags) =>
        tags.Where(tag => !string.IsNullOrWhiteSpace(tag))
            .Select(tag => tag!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
}

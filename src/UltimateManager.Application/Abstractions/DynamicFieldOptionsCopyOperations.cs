using System.Text.Json;

namespace UltimateManager.Application.Abstractions;

/// <summary>Pure conversion of stored Dropdown options into the editor's copy input format.</summary>
public static class DynamicFieldOptionsCopyOperations
{
    /// <summary>
    /// Returns the semicolon-delimited input expected by the existing editor only when
    /// the source contains at least two valid JSON string options.
    /// Invalid or incomplete legacy data leaves the destination's default options intact.
    /// </summary>
    public static bool TryCreateCopyText(string? optionsJson, out string copyText)
    {
        copyText = string.Empty;
        if (string.IsNullOrWhiteSpace(optionsJson))
            return false;

        try
        {
            var deserializedOptions = JsonSerializer.Deserialize<List<string>>(optionsJson);
            if (deserializedOptions is null)
                return false;

            // Match UpdateFieldOptionsAsync normalization before producing its delimited input.
            // Otherwise null/blank or duplicate JSON entries can collapse to fewer than two
            // options later and make an otherwise valid page duplication fail.
            var options = deserializedOptions
                .Where(option => !string.IsNullOrWhiteSpace(option))
                .Select(option => option!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (options.Length < 2 ||
                options.Any(option => option.Contains(';') || option.Contains('\r') || option.Contains('\n')))
                return false;

            copyText = string.Join("; ", options);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

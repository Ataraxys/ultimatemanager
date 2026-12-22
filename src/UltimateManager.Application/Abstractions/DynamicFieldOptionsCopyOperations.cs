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
            var options = JsonSerializer.Deserialize<List<string>>(optionsJson);
            if (options is not { Count: >= 2 })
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

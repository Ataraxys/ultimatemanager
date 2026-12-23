namespace UltimateManager.Services;

/// <summary>
/// Creates a private-app document path without allowing picker-supplied names
/// to introduce path segments or escape the documents directory.
/// </summary>
public static class DocumentStoragePath
{
    private static readonly HashSet<char> InvalidFileNameCharacters =
        Path.GetInvalidFileNameChars()
            .Concat("<>:\"/\\|?*")
            .ToHashSet();

    public static string CreateDestinationPath(string documentsDirectory, string originalFileName)
    {
        if (string.IsNullOrWhiteSpace(documentsDirectory))
            throw new ArgumentException("Le dossier des documents est obligatoire.", nameof(documentsDirectory));
        if (string.IsNullOrWhiteSpace(originalFileName))
            throw new ArgumentException("Le nom du document est obligatoire.", nameof(originalFileName));

        var leafName = originalFileName.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .LastOrDefault() ?? string.Empty;
        var safeName = new string(leafName
            .Where(character => !InvalidFileNameCharacters.Contains(character) && !char.IsControl(character))
            .ToArray()).Trim().Trim('.');
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "document";
        if (safeName.Length > 120)
            safeName = safeName[..120];

        return Path.Combine(documentsDirectory, $"{Guid.NewGuid():N}_{safeName}");
    }
}

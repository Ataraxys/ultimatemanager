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

    public const long MaximumDocumentBytes = 512L * 1024 * 1024;

    public static bool IsStoredDocumentPath(string documentsDirectory, string documentPath)
    {
        if (string.IsNullOrWhiteSpace(documentsDirectory) || string.IsNullOrWhiteSpace(documentPath))
            return false;

        try
        {
            var root = Path.GetFullPath(documentsDirectory);
            var candidate = Path.GetFullPath(documentPath);
            var relative = Path.GetRelativePath(root, candidate);
            return !Path.IsPathRooted(relative) &&
                   relative != "." &&
                   relative != ".." &&
                   !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                   !relative.StartsWith($"..{Path.AltDirectorySeparatorChar}", StringComparison.Ordinal);
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or NotSupportedException)
        {
            return false;
        }
    }

    public static async Task CopyToFileAsync(
        Stream source,
        string destinationPath,
        long maximumBytes = MaximumDocumentBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (!source.CanRead)
            throw new ArgumentException("Le flux source doit être lisible.", nameof(source));
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("Le chemin de destination est obligatoire.", nameof(destinationPath));
        if (maximumBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));

        var temporaryPath = destinationPath + $".{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var target = new FileStream(
                temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            {
                var buffer = new byte[81920];
                long totalBytes = 0;
                while (true)
                {
                    var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                    if (read == 0)
                        break;

                    totalBytes = checked(totalBytes + read);
                    if (totalBytes > maximumBytes)
                        throw new InvalidDataException("Le document dépasse la taille maximale autorisée.");

                    await target.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                }

                await target.FlushAsync(cancellationToken);
            }

            File.Move(temporaryPath, destinationPath);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }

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

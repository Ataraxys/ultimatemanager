using UltimateManager.Application.Backups;

namespace UltimateManager.Infrastructure.Backups;

/// <summary>
/// Reads attachment bytes from the local file system.
/// </summary>
public sealed class LocalBackupAttachmentReader : IBackupAttachmentReader
{
    public async Task CopyToAsync(
        string filePath,
        string displayFileName,
        Stream destination,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(destination);

        if (!File.Exists(filePath))
        {
            throw new FileNotFoundException(
                $"La pièce jointe « {displayFileName} » est introuvable et ne peut pas être sauvegardée.",
                filePath);
        }

        await using var source = new FileStream(
            filePath, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
        await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
    }
}

using System.IO.Compression;
using UltimateManager.Application.Backups;

namespace UltimateManager.Infrastructure.Backups;

/// <summary>
/// ZIP implementation with temporary-file publication to preserve the last valid archive.
/// </summary>
public sealed class ZipBackupArchiveWriter : IBackupArchiveWriter
{
    public async Task WriteAsync(
        string archivePath,
        IReadOnlyCollection<BackupArchiveEntry> entries,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        ArgumentNullException.ThrowIfNull(entries);

        var fullPath = Path.GetFullPath(archivePath);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("Le dossier de sauvegarde est introuvable.");
        Directory.CreateDirectory(directory);

        var temporaryPath = fullPath + ".tmp";
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using (var file = new FileStream(
                temporaryPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None,
                bufferSize: 81920, FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                {
                    foreach (var item in entries)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        ValidateEntryName(item.EntryName);
                        var entry = archive.CreateEntry(item.EntryName, CompressionLevel.Optimal);
                        await using var entryStream = entry.Open();
                        await item.WriteContentAsync(entryStream, cancellationToken).ConfigureAwait(false);
                    }
                }

                await file.FlushAsync(cancellationToken).ConfigureAwait(false);
                file.Flush(flushToDisk: true);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static void ValidateEntryName(string entryName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entryName);
        var normalized = entryName.Replace('\\', '/');
        if (normalized.StartsWith('/') ||
            normalized.Split('/').Any(segment => segment is "." or "..") ||
            normalized.Contains(':'))
        {
            throw new InvalidDataException($"Nom d'entrée ZIP invalide : {entryName}");
        }
    }
}

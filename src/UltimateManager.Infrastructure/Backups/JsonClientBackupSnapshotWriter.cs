using System.Text.Json;
using UltimateManager.Application.Backups;
using UltimateManager.Domain.Clients;

namespace UltimateManager.Infrastructure.Backups;

/// <summary>
/// Writes the portable contact snapshot as JSON using an atomic replace.
/// </summary>
public sealed class JsonClientBackupSnapshotWriter : IClientBackupSnapshotWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    public JsonClientBackupSnapshotWriter(string backupFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupFilePath);
        BackupFilePath = backupFilePath;
    }

    public string BackupFilePath { get; }

    public async Task RegenerateAsync(
        IEnumerable<Client> clients,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clients);
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(BackupFilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = BackupFilePath + ".tmp";
        try
        {
            await using (var stream = new FileStream(
                temporaryPath,
                FileMode.Create,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                options: FileOptions.Asynchronous | FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(
                    stream,
                    clients.ToList(),
                    SerializerOptions,
                    cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, BackupFilePath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }
}

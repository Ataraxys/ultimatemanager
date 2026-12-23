using System.Text.Json;
using UltimateManager.Models;

namespace UltimateManager.Services;

public sealed class ClientBackupService : IClientBackupService
{
    internal const long MaximumBackupBytes = 64L * 1024 * 1024;

    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    // The service is registered as a singleton, but several client mutations can
    // request a backup concurrently. Serialize publication of the shared backup file.
    private readonly SemaphoreSlim _regenerationGate = new(1, 1);

    public string BackupFilePath => Path.Combine(FileSystem.AppDataDirectory, "clients-backup.json");

    public async Task RegenerateAsync(IEnumerable<Client> clients, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(clients);

        await _regenerationGate.WaitAsync(cancellationToken);
        string? temporaryPath = null;
        try
        {
            var backupFilePath = BackupFilePath;
            temporaryPath = $"{backupFilePath}.{Guid.NewGuid():N}.tmp";
            var directory = Path.GetDirectoryName(backupFilePath)
                ?? throw new InvalidOperationException("Le dossier de sauvegarde est introuvable.");
            Directory.CreateDirectory(directory);

            // Materialize the input while holding the gate so lazy enumerables are
            // fully consumed before the backup is published.
            var snapshot = clients.ToList();
            await using (var stream = File.Create(temporaryPath))
            await using (var boundedStream = new BoundedWriteStream(
                stream, MaximumBackupBytes, leaveOpen: true))
            {
                await JsonSerializer.SerializeAsync(
                    boundedStream, snapshot, SerializerOptions, cancellationToken);
                await boundedStream.FlushAsync(cancellationToken);
                await stream.FlushAsync(cancellationToken);
            }

            // The final rename is atomic on the same volume; readers never observe
            // a partially serialized JSON file.
            File.Move(temporaryPath, backupFilePath, true);
        }
        finally
        {
            try
            {
                if (temporaryPath is not null && File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            finally
            {
                _regenerationGate.Release();
            }
        }
    }

    public async Task ShareAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(BackupFilePath))
        {
            return;
        }

        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Sauvegarde des clients",
            File = new ShareFile(BackupFilePath)
        });
    }

    public async Task<IReadOnlyList<Client>> PickAndReadAsync(CancellationToken cancellationToken = default)
    {
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Sélectionner une sauvegarde de clients",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["application/json"],
                [DevicePlatform.iOS] = ["public.json"],
                [DevicePlatform.MacCatalyst] = ["public.json"],
                [DevicePlatform.WinUI] = [".json"]
            })
        });

        if (file is null)
        {
            return [];
        }

        await using var stream = await file.OpenReadAsync();
        var importedClients = await BoundedJsonStreamReader.DeserializeAsync<List<Client?>>(
            stream, SerializerOptions, MaximumBackupBytes, cancellationToken);
        return BoundedJsonStreamReader.ValidateRecords(importedClients, client => client.Id);
    }
}

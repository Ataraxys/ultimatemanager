using System.Text.Json;
using UltimateManager.Application.Backups;
using UltimateManager.Models;
using UltimateManager.Infrastructure.Backups;

namespace UltimateManager.Services;

public sealed class ClientBackupService : IClientBackupService, IClientBackupSnapshotService
{
    private readonly IClientBackupSnapshotWriter _snapshotWriter;

    public ClientBackupService(IClientBackupSnapshotWriter? snapshotWriter = null)
    {
        _snapshotWriter = snapshotWriter ?? new JsonClientBackupSnapshotWriter(
            Path.Combine(FileSystem.AppDataDirectory, "clients-backup.json"));
    }

    public string BackupFilePath => _snapshotWriter.BackupFilePath;

    public async Task RegenerateAsync(IEnumerable<Client> clients, CancellationToken cancellationToken = default)
    {
        await _snapshotWriter.RegenerateAsync(clients, cancellationToken);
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
        return await JsonSerializer.DeserializeAsync<List<Client>>(stream, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            WriteIndented = true
        }, cancellationToken) ?? [];
    }
}

using System.Text.Json;
using UltimateManager.Application.Serialization;
using UltimateManager.Domain.DynamicForms;
using UltimateManager.Domain.ValueObjects;

namespace UltimateManager.Application.Backups;

public sealed class CompleteBackupService : ICompleteBackupService, IAsyncDisposable
{
    private const int CurrentFormatVersion = 3;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly ICompleteBackupSnapshotReader _snapshotReader;
    private readonly IClientBackupSnapshotService _clientBackupSnapshotService;
    private readonly IDynamicFieldValueSerializer _valueSerializer;
    private readonly IBackupArchiveWriter _archiveWriter;
    private readonly IBackupAttachmentReader _attachmentReader;
    private readonly string _backupFilePath;
    private readonly SemaphoreSlim _backupLock = new(1, 1);

    public CompleteBackupService(
        ICompleteBackupSnapshotReader snapshotReader,
        IClientBackupSnapshotService clientBackupSnapshotService,
        IDynamicFieldValueSerializer valueSerializer,
        IBackupArchiveWriter archiveWriter,
        IBackupAttachmentReader attachmentReader,
        string backupFilePath)
    {
        if (string.IsNullOrWhiteSpace(backupFilePath))
        {
            throw new ArgumentException("Le chemin du fichier de sauvegarde est obligatoire.", nameof(backupFilePath));
        }

        _snapshotReader = snapshotReader;
        _clientBackupSnapshotService = clientBackupSnapshotService;
        _valueSerializer = valueSerializer;
        _archiveWriter = archiveWriter;
        _attachmentReader = attachmentReader;
        _backupFilePath = Path.GetFullPath(backupFilePath);
    }

    public string BackupFilePath => _backupFilePath;

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        await _backupLock.WaitAsync(cancellationToken);
        try
        {
            var snapshot = await _snapshotReader.ReadAsync(cancellationToken);

            var exportedValues = new List<BackupFieldValue>(snapshot.Values.Count);
            var attachments = new List<(string EntryName, string FilePath, string FileName)>();
            var fieldTypes = snapshot.Fields.ToDictionary(field => field.Id, field => field.FieldType);
            foreach (var value in snapshot.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var exportedValue = new BackupFieldValue
                {
                    Id = value.Id,
                    EntityRecordId = value.EntityRecordId,
                    FieldDefinitionId = value.FieldDefinitionId,
                    ValueJson = value.ValueJson,
                    UpdatedAt = value.UpdatedAt
                };
                if (fieldTypes.GetValueOrDefault(value.FieldDefinitionId) == FieldType.Document)
                {
                    var document = _valueSerializer.Deserialize<DocumentValue>(value.ValueJson);
                    if (document is null)
                    {
                        throw new InvalidDataException("Une valeur de document est invalide et ne peut pas être sauvegardée.");
                    }

                    var entryName = $"attachments/{Guid.NewGuid():N}_{SanitizeFileName(document.FileName)}";
                    exportedValue.ValueJson = _valueSerializer.Serialize(new DocumentValue
                    {
                        FileName = document.FileName,
                        ContentType = document.ContentType,
                        FilePath = entryName
                    });
                    attachments.Add((entryName, document.FilePath, document.FileName));
                }
                exportedValues.Add(exportedValue);
            }

            var manifest = new BackupManifest
            {
                FormatVersion = CurrentFormatVersion,
                CreatedAt = DateTime.UtcNow,
                WorkspaceId = snapshot.Workspace.Id
            };
            var entries = new List<BackupArchiveEntry>
            {
                CreateJsonEntry("manifest.json", manifest),
                CreateJsonEntry("workspace.json", snapshot.Workspace),
                CreateJsonEntry("meetings.json", snapshot.Meetings),
                CreateJsonEntry("clients.json", snapshot.Clients),
                CreateJsonEntry("templates.json", snapshot.Templates),
                CreateJsonEntry("blocks.json", snapshot.Blocks),
                CreateJsonEntry("block-templates.json", snapshot.BlockTemplates),
                CreateJsonEntry("block-template-fields.json", snapshot.BlockTemplateFields),
                CreateJsonEntry("fields.json", snapshot.Fields),
                CreateJsonEntry("records.json", snapshot.Records),
                CreateJsonEntry("record-blocks.json", snapshot.RecordBlocks),
                CreateJsonEntry("values.json", exportedValues)
            };
            entries.AddRange(attachments.Select(attachment => new BackupArchiveEntry(
                attachment.EntryName,
                (target, token) => _attachmentReader.CopyToAsync(
                    attachment.FilePath,
                    attachment.FileName,
                    target,
                    token))));

            await _archiveWriter.WriteAsync(BackupFilePath, entries, cancellationToken);
            await _clientBackupSnapshotService.RegenerateAsync(snapshot.Clients, cancellationToken);
        }
        finally
        {
            _backupLock.Release();
        }
    }

    public Task<bool> PickAndRestoreAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<bool>(new NotSupportedException(ICompleteBackupService.RestoreUnavailableMessage));

    private static BackupArchiveEntry CreateJsonEntry<T>(string name, T value) =>
        new(name, (stream, cancellationToken) =>
            JsonSerializer.SerializeAsync(stream, value, SerializerOptions, cancellationToken));

    private static string SanitizeFileName(string fileName)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(fileName.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "document" : sanitized;
    }

    private sealed class BackupManifest
    {
        public int FormatVersion { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid WorkspaceId { get; set; }
    }
}

namespace UltimateManager.Application.Backups;

public interface ICompleteBackupService
{
    const string RestoreUnavailableMessage =
        "La restauration d’archives est temporairement désactivée afin de protéger les données existantes. Les sauvegardes peuvent toujours être créées et partagées.";

    string BackupFilePath { get; }

    Task CreateAsync(CancellationToken cancellationToken = default);

    Task<bool> PickAndRestoreAsync(CancellationToken cancellationToken = default);
}

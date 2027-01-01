using System.IO.Compression;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using DomainMeeting = UltimateManager.Domain.Entities.Meeting;
using PresentationMeeting = UltimateManager.Models.Meeting;
using UltimateManager.Domain.Enums;
using UltimateManager.Models;
using UltimateManager.Models.Backup;

namespace UltimateManager.Services;

public sealed class CompleteBackupService : ICompleteBackupService, IAsyncDisposable
{
    private const int CurrentFormatVersion = 5;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly ICompleteBackupSnapshotRepository _snapshotRepository;
    private readonly IClientBackupService _legacyBackupService;
    private readonly DynamicFieldValueSerializer _valueSerializer;
    private readonly SemaphoreSlim _backupLock = new(1, 1);

    public CompleteBackupService(
        ICompleteBackupSnapshotRepository snapshotRepository,
        IClientBackupService legacyBackupService,
        DynamicFieldValueSerializer valueSerializer)
    {
        _snapshotRepository = snapshotRepository ?? throw new ArgumentNullException(nameof(snapshotRepository));
        _legacyBackupService = legacyBackupService ?? throw new ArgumentNullException(nameof(legacyBackupService));
        _valueSerializer = valueSerializer ?? throw new ArgumentNullException(nameof(valueSerializer));
    }

    public string BackupFilePath => Path.Combine(FileSystem.AppDataDirectory, "UltimateManager-backup.zip");

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    public async Task CreateAsync(CancellationToken cancellationToken = default)
    {
        await _backupLock.WaitAsync(cancellationToken);
        var temporaryPath = BackupFilePath + ".tmp";
        try
        {
            var persisted = await _snapshotRepository.GetAsync(cancellationToken);
            var meetings = persisted.Meetings.Select(MapMeeting).ToList();
            var workspace = Deserialize<BackupArchiveWorkspace>(persisted.WorkspaceJson);
            var clients = persisted.Contacts.Select(ContactBackupClientMapper.Map).ToList();
            var templates = Deserialize<List<BackupArchiveEntityTemplate>>(persisted.TemplatesJson);
            var blocks = Deserialize<List<BackupArchiveBlockDefinition>>(persisted.BlocksJson);
            var fields = Deserialize<List<BackupArchiveFieldDefinition>>(persisted.FieldsJson);
            var records = Deserialize<List<BackupArchiveEntityRecord>>(persisted.RecordsJson);
            var recordBlocks = Deserialize<List<BackupArchiveBlockInstance>>(persisted.RecordBlocksJson);
            var values = Deserialize<List<BackupArchiveFieldValue>>(persisted.ValuesJson);
            var blockTemplates = Deserialize<List<BackupArchiveBlockTemplate>>(persisted.BlockTemplatesJson);
            var blockTemplateFields = Deserialize<List<BackupArchiveBlockTemplateField>>(persisted.BlockTemplateFieldsJson);
            var whatsAppGroups = Deserialize<List<BackupArchiveWhatsAppGroup>>(persisted.WhatsAppGroupsJson);
            var contactWhatsAppGroups = Deserialize<List<BackupArchiveContactWhatsAppGroup>>(persisted.ContactWhatsAppGroupsJson);

            Directory.CreateDirectory(Path.GetDirectoryName(BackupFilePath)!);
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);

            await using (var fileStream = File.Create(temporaryPath))
            using (var archive = new ZipArchive(fileStream, ZipArchiveMode.Create))
            {
                await WriteJsonAsync(archive, "manifest.json", new BackupManifest
                {
                    FormatVersion = CurrentFormatVersion,
                    CreatedAt = DateTime.UtcNow,
                    WorkspaceId = persisted.WorkspaceId
                }, cancellationToken);
                await WriteJsonAsync(archive, "workspace.json", workspace, cancellationToken);
                await WriteJsonAsync(archive, "meetings.json", meetings, cancellationToken);
                await WriteJsonAsync(archive, "whatsapp-groups.json", whatsAppGroups, cancellationToken);
                await WriteJsonAsync(archive, "contact-whatsapp-groups.json", contactWhatsAppGroups, cancellationToken);
                await WriteJsonAsync(archive, "workspace-tags.json", Deserialize<JsonElement>(persisted.WorkspaceTagsJson), cancellationToken);
                await WriteJsonAsync(archive, "client-tags.json", Deserialize<JsonElement>(persisted.ClientTagsJson), cancellationToken);
                await WriteJsonAsync(archive, "list-definitions.json", Deserialize<JsonElement>(persisted.ListDefinitionsJson), cancellationToken);
                await WriteJsonAsync(archive, "list-templates.json", Deserialize<JsonElement>(persisted.ListTemplatesJson), cancellationToken);
                await WriteJsonAsync(archive, "list-record-source-links.json", Deserialize<JsonElement>(persisted.ListRecordSourceLinksJson), cancellationToken);
                await WriteJsonAsync(archive, "clients.json", clients, cancellationToken);
                await WriteJsonAsync(archive, "templates.json", templates, cancellationToken);
                await WriteJsonAsync(archive, "blocks.json", blocks, cancellationToken);
                await WriteJsonAsync(archive, "block-templates.json", blockTemplates, cancellationToken);
                await WriteJsonAsync(archive, "block-template-fields.json", blockTemplateFields, cancellationToken);
                await WriteJsonAsync(archive, "fields.json", fields, cancellationToken);
                await WriteJsonAsync(archive, "records.json", records, cancellationToken);
                await WriteJsonAsync(archive, "record-blocks.json", recordBlocks, cancellationToken);

                var exportedValues = new List<BackupArchiveFieldValue>(values.Count);
                var attachments = new List<(string EntryName, string FilePath)>();
                long attachmentBytes = 0;
                var fieldTypes = persisted.FieldTypes;
                foreach (var value in values)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var exportedValue = new BackupArchiveFieldValue
                    {
                        Id = value.Id,
                        EntityRecordId = value.EntityRecordId,
                        FieldDefinitionId = value.FieldDefinitionId,
                        ValueJson = value.ValueJson,
                        UpdatedAt = value.UpdatedAt
                    };
                    if (fieldTypes.TryGetValue(value.FieldDefinitionId, out var fieldType) &&
                        fieldType == (int)FieldType.Document)
                    {
                        var document = _valueSerializer.Deserialize<DocumentValue>(value.ValueJson);
                        if (document is null)
                            throw new InvalidDataException("Une valeur de document est invalide et ne peut pas être sauvegardée.");

                        var documentsDirectory = Path.Combine(FileSystem.AppDataDirectory, "documents");
                        if (!DocumentStoragePath.IsStoredDocumentPath(documentsDirectory, document.FilePath))
                        {
                            throw new InvalidDataException(
                                $"Le document référencé « {document.FileName} » ne se trouve pas dans le stockage privé de l’application.");
                        }

                        if (!File.Exists(document.FilePath))
                        {
                            throw new FileNotFoundException(
                                $"Le document référencé « {document.FileName} » est absent; la sauvegarde complète est annulée.",
                                document.FilePath);
                        }

                        // Reject oversized source files before copying them into the temporary
                        // archive. The post-write validator remains the authoritative check,
                        // because a file can change while it is being copied.
                        var documentLength = new FileInfo(document.FilePath).Length;
                        BackupArchiveValidator.ValidateAttachmentSize(documentLength, ref attachmentBytes);

                        var entryName = $"attachments/{Guid.NewGuid():N}_{SanitizeFileName(document.FileName)}";
                        exportedValue.ValueJson = _valueSerializer.Serialize(new DocumentValue
                        {
                            FileName = document.FileName,
                            ContentType = document.ContentType,
                            FilePath = entryName
                        });
                        attachments.Add((entryName, document.FilePath));
                    }
                    exportedValues.Add(exportedValue);
                }

                await WriteJsonAsync(archive, "values.json", exportedValues, cancellationToken);
                long copiedAttachmentBytes = 0;
                foreach (var attachment in attachments)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var remainingArchiveBytes = BackupArchiveValidator.MaximumExpandedArchiveBytes - copiedAttachmentBytes;
                    var maximumAttachmentBytes = Math.Min(
                        BackupArchiveValidator.MaximumExpandedEntryBytes,
                        remainingArchiveBytes);
                    var entry = archive.CreateEntry(attachment.EntryName, CompressionLevel.Fastest);
                    await using var target = entry.Open();
                    await using var source = File.OpenRead(attachment.FilePath);
                    var copiedLength = await CopyAttachmentPayloadAsync(
                        source, target, maximumAttachmentBytes, cancellationToken);
                    BackupArchiveValidator.ValidateAttachmentSize(copiedLength, ref copiedAttachmentBytes);
                }
            }

            await using (var validationStream = File.OpenRead(temporaryPath))
            using (var validationArchive = new ZipArchive(validationStream, ZipArchiveMode.Read))
            {
                BackupArchiveValidator.Validate(validationArchive, persisted.WorkspaceId);
            }

            File.Move(temporaryPath, BackupFilePath, true);
            await _legacyBackupService.RegenerateAsync(clients, cancellationToken);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
            finally
            {
                // Cleanup failures must never strand the backup semaphore.
                _backupLock.Release();
            }
        }
    }

    public async Task CreateAndShareAsync(CancellationToken cancellationToken = default)
    {
        await CreateAsync(cancellationToken);
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = "Sauvegarde complète UltimateManager",
            File = new ShareFile(BackupFilePath)
        });
    }

    public Task<bool> PickAndRestoreAsync(CancellationToken cancellationToken = default) =>
        Task.FromException<bool>(new NotSupportedException(ICompleteBackupService.RestoreUnavailableMessage));

    private static T Deserialize<T>(string json) =>
        JsonSerializer.Deserialize<T>(json, SerializerOptions)
        ?? throw new InvalidDataException($"Une section de la sauvegarde ({typeof(T).Name}) est invalide.");

    private static PresentationMeeting MapMeeting(DomainMeeting meeting) => new()
    {
        Id = meeting.Id,
        WorkspaceId = meeting.WorkspaceId,
        ContactId = meeting.ContactId,
        StartAt = meeting.StartAt,
        EndAt = meeting.EndAt,
        Title = meeting.Title,
        IsAllDay = meeting.IsAllDay,
        Location = meeting.Location,
        Notes = meeting.Notes,
        Status = meeting.Status,
        CreatedAt = meeting.CreatedAt,
        UpdatedAt = meeting.UpdatedAt
    };

    internal static async Task<long> CopyAttachmentPayloadAsync(
        Stream source,
        Stream destination,
        long maximumBytes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        if (!source.CanRead)
            throw new ArgumentException("Le flux source doit être lisible.", nameof(source));
        if (!destination.CanWrite)
            throw new ArgumentException("Le flux de destination doit être accessible en écriture.", nameof(destination));
        if (maximumBytes < 0)
            throw new ArgumentOutOfRangeException(nameof(maximumBytes));

        var buffer = new byte[81920];
        long totalBytes = 0;
        while (true)
        {
            var read = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            if (read == 0)
                return totalBytes;

            long nextTotal;
            try
            {
                nextTotal = checked(totalBytes + read);
            }
            catch (OverflowException exception)
            {
                throw new InvalidDataException("La pièce jointe dépasse la taille maximale autorisée.", exception);
            }

            if (nextTotal > maximumBytes)
                throw new InvalidDataException("La pièce jointe dépasse la taille maximale autorisée.");

            await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
            totalBytes = nextTotal;
        }
    }

    private static async Task WriteJsonAsync<T>(ZipArchive archive, string name, T value, CancellationToken cancellationToken)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
        await using var stream = entry.Open();
        await JsonSerializer.SerializeAsync(stream, value, SerializerOptions, cancellationToken);
    }

    private static string SanitizeFileName(string fileName)
    {
        // ZIP entry validation is deliberately platform-independent. Do not rely
        // only on Path.GetInvalidFileNameChars(), which differs between Android,
        // Windows and Unix and could leave a name rejected by our own validator.
        var invalid = Path.GetInvalidFileNameChars();
        var sanitized = new string(fileName.Select(character =>
            invalid.Contains(character) || character is '/' or '\\' or ':' || char.IsControl(character)
                ? '_'
                : character).ToArray());
        return string.IsNullOrWhiteSpace(sanitized) ? "document" : sanitized;
    }

    private sealed class BackupManifest
    {
        public int FormatVersion { get; set; }
        public DateTime CreatedAt { get; set; }
        public Guid WorkspaceId { get; set; }
    }
}

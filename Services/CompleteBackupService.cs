using System.IO.Compression;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence;
using UltimateManager.Infrastructure.Persistence.Meetings;
using UltimateManager.Infrastructure.Persistence.Contacts;
using DomainContact = UltimateManager.Domain.Entities.Contact;
using DomainMeeting = UltimateManager.Domain.Entities.Meeting;
using PresentationMeeting = UltimateManager.Models.Meeting;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

public sealed class CompleteBackupService : ICompleteBackupService, IAsyncDisposable
{
    private const int CurrentFormatVersion = 2;
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true
    };

    private readonly ICompleteBackupSnapshotRepository _snapshotRepository;
    private readonly IClientBackupService _legacyBackupService;
    private readonly DynamicFieldValueSerializer _valueSerializer;
    private readonly IMeetingRepository _meetingRepository;
    private readonly SemaphoreSlim _backupLock = new(1, 1);

    public CompleteBackupService(
        ICompleteBackupSnapshotRepository snapshotRepository,
        IClientBackupService legacyBackupService,
        DynamicFieldValueSerializer valueSerializer,
        IMeetingRepository meetingRepository)
    {
        _snapshotRepository = snapshotRepository ?? throw new ArgumentNullException(nameof(snapshotRepository));
        _legacyBackupService = legacyBackupService ?? throw new ArgumentNullException(nameof(legacyBackupService));
        _valueSerializer = valueSerializer ?? throw new ArgumentNullException(nameof(valueSerializer));
        _meetingRepository = meetingRepository ?? throw new ArgumentNullException(nameof(meetingRepository));
    }

    // Compatibility overload for existing harnesses and legacy callers.
    public CompleteBackupService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        IClientBackupService legacyBackupService,
        DynamicFieldValueSerializer valueSerializer)
        : this(
            new SqliteCompleteBackupSnapshotRepository(database, workspaceContext,
                new SqliteContactRepository(database, workspaceContext)),
            legacyBackupService,
            valueSerializer,
            new SqliteMeetingRepository(database, workspaceContext))
    {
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
            var meetings = (await _meetingRepository.GetAllAsync(cancellationToken)).Select(MapMeeting).ToList();
            var workspace = Deserialize<Workspace>(persisted.WorkspaceJson);
            var clients = persisted.Contacts.Select(MapClient).ToList();
            var templates = Deserialize<List<EntityTemplate>>(persisted.TemplatesJson);
            var blocks = Deserialize<List<BlockDefinition>>(persisted.BlocksJson);
            var fields = Deserialize<List<FieldDefinition>>(persisted.FieldsJson);
            var records = Deserialize<List<EntityRecord>>(persisted.RecordsJson);
            var recordBlocks = Deserialize<List<BlockInstance>>(persisted.RecordBlocksJson);
            var values = Deserialize<List<FieldValue>>(persisted.ValuesJson);
            var blockTemplates = Deserialize<List<BlockTemplate>>(persisted.BlockTemplatesJson);
            var blockTemplateFields = Deserialize<List<BlockTemplateField>>(persisted.BlockTemplateFieldsJson);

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
                await WriteJsonAsync(archive, "clients.json", clients, cancellationToken);
                await WriteJsonAsync(archive, "templates.json", templates, cancellationToken);
                await WriteJsonAsync(archive, "blocks.json", blocks, cancellationToken);
                await WriteJsonAsync(archive, "block-templates.json", blockTemplates, cancellationToken);
                await WriteJsonAsync(archive, "block-template-fields.json", blockTemplateFields, cancellationToken);
                await WriteJsonAsync(archive, "fields.json", fields, cancellationToken);
                await WriteJsonAsync(archive, "records.json", records, cancellationToken);
                await WriteJsonAsync(archive, "record-blocks.json", recordBlocks, cancellationToken);

                var exportedValues = new List<FieldValue>(values.Count);
                var attachments = new List<(string EntryName, string FilePath)>();
                var fieldTypes = persisted.FieldTypes;
                foreach (var value in values)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var exportedValue = new FieldValue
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

                        if (!File.Exists(document.FilePath))
                        {
                            throw new FileNotFoundException(
                                $"Le document référencé « {document.FileName} » est absent; la sauvegarde complète est annulée.",
                                document.FilePath);
                        }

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
                foreach (var attachment in attachments)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var entry = archive.CreateEntry(attachment.EntryName, CompressionLevel.Fastest);
                    await using var target = entry.Open();
                    await using var source = File.OpenRead(attachment.FilePath);
                    await source.CopyToAsync(target, cancellationToken);
                }
            }

            File.Move(temporaryPath, BackupFilePath, true);
            await _legacyBackupService.RegenerateAsync(clients, cancellationToken);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
            _backupLock.Release();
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

    private static Client MapClient(DomainContact contact) => new()
    {
        Id = contact.Id,
        WorkspaceId = contact.WorkspaceId,
        Identity = contact.Identity,
        FirstName = contact.FirstName,
        LastName = contact.LastName,
        TagsJson = JsonSerializer.Serialize(contact.Tags),
        PhoneNumber = contact.PhoneNumber,
        Email = contact.Email,
        Address = contact.Address,
        PostalCode = contact.PostalCode,
        City = contact.City,
        Country = contact.Country,
        Latitude = contact.Latitude,
        Longitude = contact.Longitude,
        Comment = contact.Comment,
        CreatedAt = contact.CreatedAt,
        UpdatedAt = contact.UpdatedAt
    };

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

    private static async Task WriteJsonAsync<T>(ZipArchive archive, string name, T value, CancellationToken cancellationToken)
    {
        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
        await using var stream = entry.Open();
        await JsonSerializer.SerializeAsync(stream, value, SerializerOptions, cancellationToken);
    }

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

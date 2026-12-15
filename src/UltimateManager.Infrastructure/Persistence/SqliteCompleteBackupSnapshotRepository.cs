using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Meetings;
using UltimateManager.Infrastructure.Persistence.Models;
using UltimateManager.Infrastructure.Persistence.Migrations;

namespace UltimateManager.Infrastructure.Persistence;

/// <summary>
/// Reads every persisted backup section during one serialized SQLite read operation.
/// The database coordinator prevents writes from interleaving with this capture.
/// SQLite rows and legacy table details stay inside Infrastructure.
/// </summary>
public sealed class SqliteCompleteBackupSnapshotRepository : ICompleteBackupSnapshotRepository
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly SqliteMigrationRunner _migrationRunner;

    public SqliteCompleteBackupSnapshotRepository(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
        _migrationRunner = new SqliteMigrationRunner(database, SqliteMigrationCatalog.Create(workspaceContext));
    }

    public async Task<CompleteBackupSnapshot> GetAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _migrationRunner.EnsureAppliedAsync(cancellationToken);
        var workspaceId = _workspaceContext.WorkspaceId;
        if (workspaceId == Guid.Empty)
            throw new InvalidOperationException("Aucun espace de travail actif.");

        // Do not call other repositories here: they would acquire the coordinator lock again.
        // Reading all sections in this callback keeps the capture isolated from concurrent writes.
        return await _database.ReadAsync(async connection =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            var workspace = await connection.FindAsync<WorkspaceRow>(workspaceId)
                ?? throw new InvalidOperationException("L’espace de travail est introuvable.");

            var contactRows = await connection.Table<ContactRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var contacts = contactRows.Select(MapContact).ToList();

            var meetingRows = await connection.Table<MeetingRow>()
                .Where(item => item.WorkspaceId == workspaceId).OrderBy(item => item.StartAt).ToListAsync();
            var meetings = meetingRows.Select(MapMeeting).ToList();

            var templates = await connection.Table<EntityTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var templateIds = templates.Select(item => item.Id).ToHashSet();

            var blockTemplates = await connection.Table<BlockTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var blockTemplateIds = blockTemplates.Select(item => item.Id).ToHashSet();
            var blockTemplateFields = (await connection.Table<BlockTemplateFieldRow>().ToListAsync())
                .Where(item => blockTemplateIds.Contains(item.BlockTemplateId)).ToList();

            var blocks = (await connection.Table<BlockDefinitionRow>().ToListAsync())
                .Where(item => templateIds.Contains(item.TemplateId)).ToList();
            var blockIds = blocks.Select(item => item.Id).ToHashSet();
            var fields = (await connection.Table<FieldDefinitionRow>().ToListAsync())
                .Where(item => blockIds.Contains(item.BlockDefinitionId)).ToList();
            var fieldIds = fields.Select(item => item.Id).ToHashSet();

            var records = await connection.Table<EntityRecordRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var recordIds = records.Select(item => item.Id).ToHashSet();
            var recordBlocks = (await connection.Table<BlockInstanceRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId)).ToList();
            var values = (await connection.Table<FieldValueRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId) && fieldIds.Contains(item.FieldDefinitionId))
                .ToList();

            return new CompleteBackupSnapshot(
                workspace.Id,
                JsonSerializer.Serialize(workspace, SerializerOptions),
                contacts,
                meetings,
                JsonSerializer.Serialize(templates, SerializerOptions),
                JsonSerializer.Serialize(blocks, SerializerOptions),
                JsonSerializer.Serialize(fields, SerializerOptions),
                JsonSerializer.Serialize(records, SerializerOptions),
                JsonSerializer.Serialize(recordBlocks, SerializerOptions),
                JsonSerializer.Serialize(values, SerializerOptions),
                JsonSerializer.Serialize(blockTemplates, SerializerOptions),
                JsonSerializer.Serialize(blockTemplateFields, SerializerOptions),
                fields.ToDictionary(field => field.Id, field => field.FieldType));
        }, cancellationToken);
    }

    private static Contact MapContact(ContactRow row)
    {
        IReadOnlyList<string> tags;
        try { tags = JsonSerializer.Deserialize<List<string>>(row.TagsJson) ?? []; }
        catch (JsonException) { tags = []; }

        return new Contact
        {
            Id = row.Id,
            WorkspaceId = row.WorkspaceId,
            Identity = row.Identity,
            FirstName = row.FirstName,
            LastName = row.LastName,
            Tags = tags,
            PhoneNumber = row.PhoneNumber,
            Email = row.Email,
            Address = row.Address,
            PostalCode = row.PostalCode,
            City = row.City,
            Country = row.Country,
            Latitude = row.Latitude,
            Longitude = row.Longitude,
            Comment = row.Comment,
            CreatedAt = row.CreatedAt,
            UpdatedAt = row.UpdatedAt
        };
    }

    private static Meeting MapMeeting(MeetingRow row) => new()
    {
        Id = row.Id,
        WorkspaceId = row.WorkspaceId,
        ContactId = row.ContactId,
        StartAt = row.StartAt,
        EndAt = row.EndAt,
        Title = row.Title,
        IsAllDay = row.IsAllDay,
        Location = row.Location,
        Notes = row.Notes,
        Status = row.Status,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt
    };
}

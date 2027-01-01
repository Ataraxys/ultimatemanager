using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Entities;
using UltimateManager.Infrastructure.Persistence.Contacts;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;
using UltimateManager.Infrastructure.Persistence.Meetings;
using UltimateManager.Infrastructure.Persistence.Lists.Rows;
using UltimateManager.Infrastructure.Persistence.Models;
using UltimateManager.Infrastructure.Persistence.Migrations;
using UltimateManager.Infrastructure.Persistence.WhatsApp;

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
            var contacts = contactRows.Select(row => new ContactBackupSnapshot(
                row.Id,
                row.WorkspaceId,
                row.Identity,
                row.FirstName,
                row.LastName,
                row.TagsJson,
                row.PhoneNumber,
                row.Email,
                row.Address,
                row.PostalCode,
                row.City,
                row.Country,
                row.Latitude,
                row.Longitude,
                row.Comment,
                row.CreatedAt,
                row.UpdatedAt)).ToList();

            var meetingRows = await connection.Table<MeetingRow>()
                .Where(item => item.WorkspaceId == workspaceId).OrderBy(item => item.StartAt).ToListAsync();
            var meetings = meetingRows.Select(MapMeeting).ToList();
            var listDefinitions = await connection.Table<ListDefinitionRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var listTemplates = await connection.Table<ListTemplateRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var listDefinitionIds = listDefinitions.Select(item => item.Id).ToHashSet();
            var listRecordSourceLinks = (await connection.Table<ListRecordSourceLinkRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync())
                .Where(item => listDefinitionIds.Contains(item.ListDefinitionId))
                .ToList();

            var whatsAppGroups = await connection.Table<WhatsAppGroupRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var whatsAppGroupIds = whatsAppGroups.Select(item => item.Id).ToHashSet();
            var contactIds = contactRows.Select(item => item.Id).ToHashSet();
            var workspaceTags = await connection.Table<WorkspaceTagRow>()
                .Where(item => item.WorkspaceId == workspaceId)
                .ToListAsync();
            var clientTags = (await connection.Table<ClientTagRow>()
                    .Where(item => item.WorkspaceId == workspaceId)
                    .ToListAsync())
                .Where(item => contactIds.Contains(item.ClientId) &&
                               workspaceTags.Any(tag => tag.Id == item.TagId))
                .ToList();
            var contactWhatsAppGroups = (await connection.Table<ContactWhatsAppGroupRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync())
                .Where(item => whatsAppGroupIds.Contains(item.GroupId) && contactIds.Contains(item.ContactId)).ToList();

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
                .Where(item => templateIds.Contains(item.TemplateId)).ToList();

            var records = await connection.Table<EntityRecordRow>()
                .Where(item => item.WorkspaceId == workspaceId).ToListAsync();
            var recordIds = records.Select(item => item.Id).ToHashSet();
            var recordBlocks = (await connection.Table<BlockInstanceRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId)).ToList();
            // Capture every value owned by a workspace record. Filtering by known field IDs
            // would silently omit legacy/orphaned values and publish a backup that appears
            // complete while losing persisted data. The archive validator then fails closed
            // if any captured value cannot be related to a definition.
            var values = (await connection.Table<FieldValueRow>().ToListAsync())
                .Where(item => recordIds.Contains(item.EntityRecordId))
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
                fields.ToDictionary(field => field.Id, field => field.FieldType),
                JsonSerializer.Serialize(whatsAppGroups, SerializerOptions),
                JsonSerializer.Serialize(contactWhatsAppGroups, SerializerOptions))
            {
                ListDefinitionsJson = JsonSerializer.Serialize(listDefinitions, SerializerOptions),
                ListTemplatesJson = JsonSerializer.Serialize(listTemplates, SerializerOptions),
                ListRecordSourceLinksJson = JsonSerializer.Serialize(listRecordSourceLinks, SerializerOptions),
                WorkspaceTagsJson = JsonSerializer.Serialize(
                    workspaceTags.Select(ContactTagPersistence.ToDomain), SerializerOptions),
                ClientTagsJson = JsonSerializer.Serialize(clientTags.Select(item => new
                {
                    Id = item.Id,
                    WorkspaceId = item.WorkspaceId,
                    ClientId = item.ClientId,
                    TagId = item.TagId,
                    DisplayOrder = item.DisplayOrder
                }), SerializerOptions)
            };
        }, cancellationToken);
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

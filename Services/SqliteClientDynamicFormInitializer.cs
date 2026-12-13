using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Owns Contacts-specific SQLite bootstrap and legacy data migration.
/// Uses the shared database coordinator after generic schema initialization.
/// </summary>
internal sealed class SqliteClientDynamicFormInitializer
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureGenericInitialized;
    private readonly Task _initializationTask;

    public SqliteClientDynamicFormInitializer(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureGenericInitialized)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureGenericInitialized = ensureGenericInitialized;
        _initializationTask = InitializeCoreAsync();
    }

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _ensureGenericInitialized(cancellationToken);
        await _initializationTask.WaitAsync(cancellationToken);
    }

    private async Task InitializeCoreAsync()
    {
        await _ensureGenericInitialized(CancellationToken.None);
        await EnsureClientTableAsync(CancellationToken.None);
        await MigrateLegacyClientTemplatesAsync();
        await EnsureBuiltInContactTemplateAsync();
        await EnsurePrivateContactTemplatesHaveMeetingsAsync();
    }

    private async Task MigrateLegacyClientTemplatesAsync()
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            foreach (var template in connection.Table<EntityTemplate>().ToList())
            {
                if (template.OwnerEntityId is not null || template.Name == "Fiche client")
                {
                    template.IsReusable = false;
                    connection.Update(template);
                }
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.ExternalEntityId != Guid.Empty)
                .ToList();
            foreach (var record in records)
            {
                var template = connection.Find<EntityTemplate>(record.TemplateId);
                if (template is null || template.WorkspaceId != record.WorkspaceId ||
                    template.OwnerEntityId is not null ||
                    template.Name != $"Fiche de {record.ExternalEntityId:N}")
                {
                    continue;
                }

                template.OwnerEntityId = record.ExternalEntityId;
                template.OwnerEntityType = "Client";
                template.IsReusable = false;
                connection.Update(template);
            }
        });
    }

    internal async Task EnsureClientTableAsync(CancellationToken cancellationToken)
    {
        var exists = await _database.ReadAsync(async connection =>
            await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'Clients'") == 1,
            cancellationToken);
        if (exists)
        {
            var columns = await _database.ReadAsync(connection => connection.GetTableInfoAsync("Clients"), cancellationToken);
            if (columns.All(column => column.Name != nameof(Client.WorkspaceId)))
            {
                await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
                    "ALTER TABLE Clients ADD COLUMN WorkspaceId TEXT NOT NULL DEFAULT ''"), cancellationToken);
            }
        }

        await _database.ExecuteWriteAsync(connection => connection.CreateTableAsync<Client>(), cancellationToken);
        await _database.ExecuteWriteAsync(connection => connection.ExecuteAsync(
            "UPDATE Clients SET WorkspaceId = ? WHERE WorkspaceId IS NULL OR WorkspaceId = '' OR WorkspaceId = ?",
            _workspaceContext.WorkspaceId,
            Guid.Empty), cancellationToken);
    }

    private async Task EnsureBuiltInContactTemplateAsync()
    {
        var existing = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId && template.IsSystem).FirstOrDefaultAsync());
        if (existing is not null)
        {
            await EnsureMeetingsObjectAsync(existing.Id);
            return;
        }

        var now = DateTime.UtcNow;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(), WorkspaceId = _workspaceContext.WorkspaceId,
            Name = "Contact téléphone", EntityType = "Client", IsReusable = true, IsSystem = true,
            CreatedAt = now, UpdatedAt = now
        };
        var contactBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Coordonnées", DisplayOrder = 0 };
        var notesBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Notes", DisplayOrder = 1 };
        var meetingsBlock = new BlockDefinition { Id = Guid.NewGuid(), TemplateId = template.Id, Name = "Rendez-vous", DisplayOrder = 2 };
        await _database.ExecuteTransactionAsync(connection =>
        {
            if (connection.Table<EntityTemplate>().Any(item => item.WorkspaceId == _workspaceContext.WorkspaceId && item.IsSystem)) return;
            connection.Insert(template);
            connection.Insert(contactBlock);
            connection.Insert(notesBlock);
            connection.Insert(meetingsBlock);
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Adresse", FieldType = FieldType.Address, DisplayOrder = 0 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Téléphone", FieldType = FieldType.Phone, DisplayOrder = 1 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = contactBlock.Id, Label = "Email", FieldType = FieldType.Email, DisplayOrder = 2 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = notesBlock.Id, Label = "Commentaire", FieldType = FieldType.Comment, DisplayOrder = 0 });
            connection.Insert(new FieldDefinition { Id = Guid.NewGuid(), BlockDefinitionId = meetingsBlock.Id, Label = "Agenda", FieldType = FieldType.Meetings, DisplayOrder = 0 });
        });
    }

    private async Task EnsurePrivateContactTemplatesHaveMeetingsAsync()
    {
        var templateIds = await _database.ReadAsync(connection => connection.Table<EntityTemplate>()
            .Where(template => template.WorkspaceId == _workspaceContext.WorkspaceId &&
                               (template.OwnerEntityId != null || !template.IsReusable) && template.EntityType == "Client")
            .ToListAsync());
        foreach (var template in templateIds)
            await EnsureMeetingsObjectAsync(template.Id);
    }

    internal async Task EnsureMeetingsObjectAsync(Guid templateId)
    {
        await _database.ExecuteTransactionAsync(connection =>
        {
            var template = connection.Find<EntityTemplate>(templateId);
            if (template is null || template.WorkspaceId != _workspaceContext.WorkspaceId) return;

            var blocks = connection.Table<BlockDefinition>()
                .Where(block => block.TemplateId == templateId).ToList();
            var meetingsBlock = blocks.FirstOrDefault(block =>
                string.Equals(block.Name, "Rendez-vous", StringComparison.OrdinalIgnoreCase));
            if (meetingsBlock is null)
            {
                meetingsBlock = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = templateId,
                    Name = "Rendez-vous",
                    DisplayOrder = blocks.Count == 0 ? 0 : blocks.Max(block => block.DisplayOrder) + 1
                };
                connection.Insert(meetingsBlock);
            }

            var fields = connection.Table<FieldDefinition>()
                .Where(field => field.BlockDefinitionId == meetingsBlock.Id).ToList();
            if (!fields.Any(field => field.FieldType == FieldType.Meetings))
            {
                connection.Insert(new FieldDefinition
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = meetingsBlock.Id,
                    Label = "Agenda",
                    FieldType = FieldType.Meetings,
                    DisplayOrder = fields.Count == 0 ? 0 : fields.Max(field => field.DisplayOrder) + 1
                });
            }

            var records = connection.Table<EntityRecord>()
                .Where(record => record.WorkspaceId == _workspaceContext.WorkspaceId && record.TemplateId == templateId)
                .ToList();
            foreach (var record in records)
            {
                var hasInstance = connection.Table<BlockInstance>()
                    .Any(instance => instance.EntityRecordId == record.Id && instance.BlockDefinitionId == meetingsBlock.Id);
                if (!hasInstance)
                {
                    connection.Insert(new BlockInstance
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = record.Id,
                        BlockDefinitionId = meetingsBlock.Id,
                        Name = meetingsBlock.Name,
                        DisplayOrder = meetingsBlock.DisplayOrder
                    });
                }
            }
        });
    }
}

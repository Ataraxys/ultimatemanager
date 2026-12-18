using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>Creates a private Contact template and its first record atomically.</summary>
public sealed class SqliteContactTemplateProvisioningRepository : IContactTemplateProvisioningRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateProvisioningRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<ContactTemplateProvisioningResult> EnsurePrivateAsync(
        Guid workspaceId,
        Guid contactId,
        Guid sourceTemplateId,
        ReusableContactTemplateDefinition? source,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (contactId == Guid.Empty)
            throw new ArgumentException("Le contact est requis.", nameof(contactId));
        if (source is not null && !string.Equals(source.EntityType, "Client", StringComparison.Ordinal))
            throw new InvalidOperationException("Seuls les modèles de contact peuvent être provisionnés.");

        ContactTemplateProvisioningResult? result = null;
        await _database.ExecuteTransactionAsync(connection =>
        {
            var existing = connection.Table<EntityRecordRow>()
                .Where(record => record.WorkspaceId == workspaceId &&
                                record.EntityType == "Client" &&
                                record.ExternalEntityId == contactId)
                .OrderByDescending(record => record.UpdatedAt)
                .FirstOrDefault();
            if (existing is not null)
            {
                result = new ContactTemplateProvisioningResult(existing.Id, existing.TemplateId, false);
                return;
            }

            EntityTemplateRow? sourceTemplate = null;
            if (sourceTemplateId != Guid.Empty)
            {
                sourceTemplate = connection.Find<EntityTemplateRow>(sourceTemplateId);
                if (sourceTemplate is null || sourceTemplate.WorkspaceId != workspaceId ||
                    !string.Equals(sourceTemplate.EntityType, "Client", StringComparison.Ordinal))
                    throw new InvalidOperationException("Le template source de contact est introuvable dans cet espace de travail.");

                var sourceBlockIds = connection.Table<BlockDefinitionRow>()
                    .Where(block => block.TemplateId == sourceTemplateId)
                    .Select(block => block.Id)
                    .ToHashSet();
                if (source is null ||
                    source.Blocks.Any(block => block.SourceId == Guid.Empty || !sourceBlockIds.Contains(block.SourceId)) ||
                    source.Blocks.Select(block => block.SourceId).Distinct().Count() != source.Blocks.Count)
                    throw new InvalidOperationException("La définition du template source est invalide.");
            }

            var now = DateTime.UtcNow;
            var templateId = Guid.NewGuid();
            var recordId = Guid.NewGuid();
            var entityType = source?.EntityType ?? sourceTemplate?.EntityType ?? "Client";
            if (!string.Equals(entityType, "Client", StringComparison.Ordinal))
                throw new InvalidOperationException("Une fiche Contact doit utiliser un template de type Client.");
            connection.Insert(new EntityTemplateRow
            {
                Id = templateId,
                WorkspaceId = workspaceId,
                OwnerEntityId = contactId,
                OwnerEntityType = "Client",
                IsReusable = false,
                IsSystem = false,
                Name = $"Fiche de {contactId:N}",
                EntityType = entityType,
                CreatedAt = now,
                UpdatedAt = now
            });
            connection.Insert(new EntityRecordRow
            {
                Id = recordId,
                WorkspaceId = workspaceId,
                TemplateId = templateId,
                ExternalEntityId = contactId,
                EntityType = entityType,
                CreatedAt = now,
                UpdatedAt = now
            });

            if (source is null)
            {
                var blockId = Guid.NewGuid();
                connection.Insert(new BlockDefinitionRow
                {
                    Id = blockId,
                    TemplateId = templateId,
                    Name = "Adresse",
                    DisplayOrder = 0
                });
                connection.Insert(new FieldDefinitionRow
                {
                    Id = Guid.NewGuid(),
                    BlockDefinitionId = blockId,
                    TemplateId = templateId,
                    Label = "Adresse",
                    FieldType = (int)FieldType.Address,
                    DisplayOrder = 0
                });
                connection.Insert(new BlockInstanceRow
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = recordId,
                    BlockDefinitionId = blockId,
                    Name = "Adresse",
                    DisplayOrder = 0
                });
            }
            else
            {
                foreach (var sourceBlock in source.Blocks)
                {
                    var blockId = Guid.NewGuid();
                    connection.Insert(new BlockDefinitionRow
                    {
                        Id = blockId,
                        TemplateId = templateId,
                        Name = sourceBlock.Name,
                        DisplayOrder = sourceBlock.DisplayOrder
                    });
                    connection.Insert(new BlockInstanceRow
                    {
                        Id = Guid.NewGuid(),
                        EntityRecordId = recordId,
                        BlockDefinitionId = blockId,
                        Name = sourceBlock.Name,
                        DisplayOrder = sourceBlock.DisplayOrder
                    });
                    foreach (var sourceField in sourceBlock.Fields)
                    {
                        connection.Insert(new FieldDefinitionRow
                        {
                            Id = Guid.NewGuid(),
                            BlockDefinitionId = blockId,
                            TemplateId = templateId,
                            Label = sourceField.Label,
                            FieldType = (int)sourceField.FieldType,
                            DisplayOrder = sourceField.DisplayOrder,
                            OptionsJson = sourceField.OptionsJson
                        });
                    }
                }
            }

            result = new ContactTemplateProvisioningResult(recordId, templateId, true);
        }, cancellationToken);

        return result ?? throw new InvalidOperationException("La fiche Contact n’a pas pu être créée.");
    }
}
using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>SQLite adapter for reusable Contact template creation.</summary>
public sealed class SqliteContactTemplateRepository : IContactTemplateRepository
{
    private readonly ISqliteDatabase _database;

    public SqliteContactTemplateRepository(ISqliteDatabase database) =>
        _database = database ?? throw new ArgumentNullException(nameof(database));

    public async Task<Guid> SaveReusableAsync(
        Guid workspaceId,
        string name,
        ReusableContactTemplateDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (workspaceId == Guid.Empty)
            throw new ArgumentException("L’espace de travail est requis.", nameof(workspaceId));
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Le nom du modèle est requis.", nameof(name));
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(definition.Blocks);

        var templateId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await _database.ExecuteTransactionAsync(connection =>
        {
            connection.Insert(new EntityTemplateRow
            {
                Id = templateId,
                WorkspaceId = workspaceId,
                OwnerEntityId = null,
                OwnerEntityType = string.Empty,
                IsReusable = true,
                IsSystem = false,
                Name = name.Trim(),
                EntityType = string.IsNullOrWhiteSpace(definition.EntityType) ? "Client" : definition.EntityType.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            });

            foreach (var sourceBlock in definition.Blocks.OrderBy(item => item.DisplayOrder))
            {
                ArgumentNullException.ThrowIfNull(sourceBlock);
                var blockId = Guid.NewGuid();
                connection.Insert(new BlockDefinitionRow
                {
                    Id = blockId,
                    TemplateId = templateId,
                    Name = sourceBlock.Name?.Trim() ?? string.Empty,
                    DisplayOrder = sourceBlock.DisplayOrder
                });
                foreach (var field in sourceBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    ArgumentNullException.ThrowIfNull(field);
                    connection.Insert(new FieldDefinitionRow
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = blockId,
                        TemplateId = templateId,
                        Label = field.Label?.Trim() ?? string.Empty,
                        FieldType = (int)field.FieldType,
                        DisplayOrder = field.DisplayOrder,
                        OptionsJson = field.OptionsJson ?? "[]"
                    });
                }
            }
        }, cancellationToken);
        return templateId;
    }
}
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Creates the built-in contact template. Agenda is deliberately not bootstrapped
/// as a field: it is a page-level List object that users add from the template editor.
/// </summary>
public sealed class SqliteContactDynamicFormBootstrapper : IContactDynamicFormBootstrapper
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;

    public SqliteContactDynamicFormBootstrapper(ISqliteDatabase database, IWorkspaceContext workspaceContext)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _workspaceContext = workspaceContext ?? throw new ArgumentNullException(nameof(workspaceContext));
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
        await _database.ExecuteTransactionAsync(connection =>
        {
            var workspaceId = _workspaceContext.WorkspaceId;
            var systemTemplate = connection.Table<EntityTemplateRow>()
                .Where(template => template.WorkspaceId == workspaceId && template.IsSystem)
                .FirstOrDefault();

            if (systemTemplate is not null)
                return;

            var now = DateTime.UtcNow;
            systemTemplate = new EntityTemplateRow
            {
                Id = Guid.NewGuid(),
                WorkspaceId = workspaceId,
                Name = "Contact téléphone",
                EntityType = "Client",
                IsReusable = true,
                IsSystem = true,
                CreatedAt = now,
                UpdatedAt = now
            };
            connection.Insert(systemTemplate);

            var contactBlock = CreateBlock(systemTemplate.Id, "Coordonnées", 0);
            var notesBlock = CreateBlock(systemTemplate.Id, "Notes", 1);
            connection.Insert(contactBlock);
            connection.Insert(notesBlock);

            connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Adresse", FieldType.Address, 0));
            connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Téléphone", FieldType.Phone, 1));
            connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Email", FieldType.Email, 2));
            connection.Insert(CreateField(systemTemplate.Id, notesBlock.Id, "Commentaire", FieldType.Comment, 0));
        }, cancellationToken);
    }

    /// <summary>
    /// Kept as a compatibility hook for existing callers. The former Meetings field
    /// is no longer created; appointment history is now represented by a List page item.
    /// </summary>
    public async Task EnsureMeetingsObjectAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
    }

    private static BlockDefinitionRow CreateBlock(Guid templateId, string name, int order) => new()
    {
        Id = Guid.NewGuid(),
        TemplateId = templateId,
        Name = name,
        DisplayOrder = order
    };

    private static FieldDefinitionRow CreateField(Guid templateId, Guid blockId, string label, FieldType type, int order) => new()
    {
        Id = Guid.NewGuid(),
        BlockDefinitionId = blockId,
        TemplateId = templateId,
        Label = label,
        FieldType = (int)type,
        DisplayOrder = order
    };
}

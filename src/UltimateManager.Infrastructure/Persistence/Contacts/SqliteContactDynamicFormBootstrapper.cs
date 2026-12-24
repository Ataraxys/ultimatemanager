using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Creates the built-in mainstream Contact template. Agenda and its history are
/// page-level List objects, never dynamic fields.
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

            var informationBlock = CreateBlock(systemTemplate.Id, "Informations", 0);
            var contactBlock = CreateBlock(systemTemplate.Id, "Coordonnées", 1);
            var addressBlock = CreateBlock(systemTemplate.Id, "Adresse", 2);
            connection.Insert(informationBlock);
            connection.Insert(contactBlock);
            connection.Insert(addressBlock);

            connection.Insert(CreateField(systemTemplate.Id, informationBlock.Id, "Nom", FieldType.ShortText, 0));
            connection.Insert(CreateField(systemTemplate.Id, informationBlock.Id, "Prénom", FieldType.ShortText, 1));
            connection.Insert(CreateField(systemTemplate.Id, informationBlock.Id, "Société", FieldType.ShortText, 2));
            connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "Téléphone", FieldType.Phone, 0));
            connection.Insert(CreateField(systemTemplate.Id, contactBlock.Id, "E-mail", FieldType.Email, 1));
            connection.Insert(CreateField(systemTemplate.Id, addressBlock.Id, "Adresse", FieldType.Address, 0));

            var commentField = new FieldDefinitionRow
            {
                Id = Guid.NewGuid(),
                BlockDefinitionId = null,
                TemplateId = systemTemplate.Id,
                Label = "Commentaire",
                FieldType = (int)FieldType.Comment,
                DisplayOrder = 0,
                OptionsJson = "[]"
            };
            connection.Insert(commentField);

            var contactPage = new DynamicFormTemplatePage(
                Guid.NewGuid(),
                "Contact",
                0,
                [
                    new DynamicFormTemplatePageItem("Block", informationBlock.Id, null, 0),
                    new DynamicFormTemplatePageItem("Block", contactBlock.Id, null, 1),
                    new DynamicFormTemplatePageItem("Block", addressBlock.Id, null, 2),
                    new DynamicFormTemplatePageItem("Field", null, commentField.Id, 3),
                    new DynamicFormTemplatePageItem("List", null, null, 4, null, "agenda-widget")
                ]);
            var historyPage = new DynamicFormTemplatePage(
                Guid.NewGuid(),
                "Historique agenda",
                1,
                [
                    new DynamicFormTemplatePageItem("List", null, null, 0, null, "agenda")
                ]);
            systemTemplate.PageLayoutJson = JsonSerializer.Serialize(
                new DynamicFormTemplatePageLayout([contactPage, historyPage]));
            connection.Update(systemTemplate);
        }, cancellationToken);
    }

    /// <summary>
    /// Compatibility hook for older callers. Agenda is now stored as page-level List objects.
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
        DisplayOrder = order,
        OptionsJson = "[]"
    };
}

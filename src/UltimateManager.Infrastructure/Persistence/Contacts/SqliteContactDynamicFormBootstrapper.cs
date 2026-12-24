using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using UltimateManager.Application.Abstractions;
using UltimateManager.Domain.Enums;
using UltimateManager.Infrastructure.Persistence.DynamicForms.Rows;

namespace UltimateManager.Infrastructure.Persistence.Contacts;

/// <summary>
/// Creates and upgrades the built-in mainstream Contact template. Agenda and its
/// history are page-level List objects, never dynamic fields.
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

            var now = DateTime.UtcNow;
            if (systemTemplate is null)
            {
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
            }

            // Reuse existing definition IDs when upgrading older installations.
            var blocks = connection.Table<BlockDefinitionRow>()
                .Where(block => block.TemplateId == systemTemplate.Id)
                .ToList();

            BlockDefinitionRow EnsureBlock(string name, int order)
            {
                var block = blocks.FirstOrDefault(item =>
                    string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase));
                if (block is null)
                {
                    block = CreateBlock(systemTemplate.Id, name, order);
                    connection.Insert(block);
                    blocks.Add(block);
                }
                else if (block.DisplayOrder != order)
                {
                    block.DisplayOrder = order;
                    connection.Update(block);
                }

                return block;
            }

            var informationBlock = EnsureBlock("Informations", 0);
            var contactBlock = EnsureBlock("Coordonnées", 1);
            var addressBlock = EnsureBlock("Adresse", 2);
            var commentsBlock = EnsureBlock("Commentaires", 3);

            var fields = connection.Table<FieldDefinitionRow>()
                .Where(field => field.TemplateId == systemTemplate.Id)
                .ToList();

            FieldDefinitionRow EnsureField(
                string label, FieldType type, Guid? blockId, int order, params string[] aliases)
            {
                var field = fields.FirstOrDefault(item =>
                    item.FieldType == (int)type &&
                    (string.Equals(item.Label, label, StringComparison.OrdinalIgnoreCase) ||
                     aliases.Contains(item.Label, StringComparer.OrdinalIgnoreCase)));
                if (field is null)
                {
                    field = new FieldDefinitionRow
                    {
                        Id = Guid.NewGuid(),
                        TemplateId = systemTemplate.Id,
                        Label = label,
                        FieldType = (int)type,
                        OptionsJson = "[]"
                    };
                    connection.Insert(field);
                    fields.Add(field);
                }

                var normalizedOptions = string.IsNullOrWhiteSpace(field.OptionsJson) ? "[]" : field.OptionsJson;
                if (field.BlockDefinitionId != blockId ||
                    !string.Equals(field.Label, label, StringComparison.Ordinal) ||
                    field.DisplayOrder != order ||
                    !string.Equals(field.OptionsJson, normalizedOptions, StringComparison.Ordinal))
                {
                    field.BlockDefinitionId = blockId;
                    field.Label = label;
                    field.DisplayOrder = order;
                    field.OptionsJson = normalizedOptions;
                    connection.Update(field);
                }
                return field;
            }

            EnsureField("Nom", FieldType.ShortText, informationBlock.Id, 0);
            EnsureField("Prénom", FieldType.ShortText, informationBlock.Id, 1);
            EnsureField("Société", FieldType.ShortText, informationBlock.Id, 2);
            EnsureField("Téléphone", FieldType.Phone, contactBlock.Id, 0);
            EnsureField("E-mail", FieldType.Email, contactBlock.Id, 1, "Email");
            EnsureField("Adresse", FieldType.Address, addressBlock.Id, 0);
            EnsureField("Commentaire", FieldType.Comment, commentsBlock.Id, 0);
            EnsureField("Notes complémentaires", FieldType.LongText, commentsBlock.Id, 1);

            // Remove legacy agenda fields from the system template; agenda is represented only by Lists.
            foreach (var legacyAgendaField in fields.Where(field =>
                         field.FieldType == (int)FieldType.Meetings ||
                         field.FieldType == (int)FieldType.AgendaHistory).ToList())
            {
                connection.Delete(legacyAgendaField);
                fields.Remove(legacyAgendaField);
            }

            // The former starter template placed Commentaire inside a Notes block.
            // Remove only now-empty legacy blocks; private contact templates are untouched.
            foreach (var legacyBlock in blocks.Where(block =>
                         block.Id != informationBlock.Id &&
                         block.Id != contactBlock.Id &&
                         block.Id != addressBlock.Id &&
                          block.Id != commentsBlock.Id).ToList())
            {
                var stillHasFields = fields.Any(field => field.BlockDefinitionId == legacyBlock.Id);
                if (!stillHasFields)
                    connection.Delete(legacyBlock);
            }

            var contactPage = new DynamicFormTemplatePage(
                StablePageId(systemTemplate.Id, "contact"),
                "Contact",
                0,
                [
                    new DynamicFormTemplatePageItem("Block", informationBlock.Id, null, 0),
                    new DynamicFormTemplatePageItem("Block", contactBlock.Id, null, 1),
                    new DynamicFormTemplatePageItem("Block", addressBlock.Id, null, 2),
                    new DynamicFormTemplatePageItem("Block", commentsBlock.Id, null, 3),
                    new DynamicFormTemplatePageItem("List", null, null, 4, null, "agenda-widget")
                ]);
            var historyPage = new DynamicFormTemplatePage(
                StablePageId(systemTemplate.Id, "agenda-history"),
                "Historique agenda",
                1,
                [
                    new DynamicFormTemplatePageItem("List", null, null, 0, null, "agenda")
                ]);
            var pageLayoutJson = JsonSerializer.Serialize(
                new DynamicFormTemplatePageLayout([contactPage, historyPage]));
            if (!string.Equals(systemTemplate.PageLayoutJson, pageLayoutJson, StringComparison.Ordinal))
            {
                systemTemplate.PageLayoutJson = pageLayoutJson;
                systemTemplate.UpdatedAt = now;
                connection.Update(systemTemplate);
            }
        }, cancellationToken);
    }

    /// <summary>Compatibility hook for older callers. Agenda is now stored as page-level List objects.</summary>
    public async Task EnsureMeetingsObjectAsync(Guid templateId, CancellationToken cancellationToken = default)
    {
        await _workspaceContext.EnsureInitializedAsync(cancellationToken);
    }

    private static Guid StablePageId(Guid templateId, string key)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{templateId:N}:{key}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static BlockDefinitionRow CreateBlock(Guid templateId, string name, int order) => new()
    {
        Id = Guid.NewGuid(),
        TemplateId = templateId,
        Name = name,
        DisplayOrder = order
    };
}

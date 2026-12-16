using SQLite;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// Atomically creates a client, its private dynamic template, its record,
/// cloned block/field definitions, block instances and initial field values.
/// </summary>
internal sealed class SqliteClientCreationService
{
    private readonly ISqliteDatabase _database;
    private readonly IWorkspaceContext _workspaceContext;
    private readonly Func<CancellationToken, Task> _ensureInitializedAsync;
    private readonly Func<CancellationToken, Task> _ensureClientTableAsync;
    private readonly Func<Guid, CancellationToken, Task<EntityRecordModel?>> _getRecordAsync;

    internal SqliteClientCreationService(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureInitializedAsync,
        Func<CancellationToken, Task> ensureClientTableAsync,
        Func<Guid, CancellationToken, Task<EntityRecordModel?>> getRecordAsync)
    {
        _database = database;
        _workspaceContext = workspaceContext;
        _ensureInitializedAsync = ensureInitializedAsync;
        _ensureClientTableAsync = ensureClientTableAsync;
        _getRecordAsync = getRecordAsync;
    }

internal async Task<EntityRecordModel> CreateClientWithDraftAsync(
        Client client,
        TemplateDefinition draft,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(fieldValues);
        await _ensureInitializedAsync(cancellationToken);
        await _ensureClientTableAsync(cancellationToken);

        var sourceFields = draft.Blocks.SelectMany(block => block.Fields).ToList();
        if (sourceFields.Select(field => field.Id).Distinct().Count() != sourceFields.Count ||
            fieldValues.Keys.Any(fieldId => sourceFields.All(field => field.Id != fieldId)))
        {
            throw new InvalidOperationException("La structure de la fiche contient des champs invalides ou dupliqués.");
        }

        var now = DateTime.UtcNow;
        client.WorkspaceId = _workspaceContext.WorkspaceId;
        client.CreatedAt = client.CreatedAt == default ? now : client.CreatedAt;
        client.UpdatedAt = now;
        var template = new EntityTemplate
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            OwnerClientId = client.Id,
            IsReusable = false,
            Name = $"Fiche de {client.Id:N}",
            EntityType = string.IsNullOrWhiteSpace(draft.Template.EntityType) ? "Client" : draft.Template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var record = new EntityRecord
        {
            Id = Guid.NewGuid(),
            WorkspaceId = _workspaceContext.WorkspaceId,
            TemplateId = template.Id,
            ExternalEntityId = client.Id,
            EntityType = template.EntityType,
            CreatedAt = now,
            UpdatedAt = now
        };
        var clonedFields = new Dictionary<Guid, Guid>();

        await _database.ExecuteTransactionAsync(connection =>
        {
            if (connection.Find<Client>(client.Id) is not null)
            {
                throw new InvalidOperationException("Un client portant cet identifiant existe déjà.");
            }

            connection.Insert(client);
            connection.Insert(template);
            connection.Insert(record);
            foreach (var draftBlock in draft.Blocks.OrderBy(item => item.Block.DisplayOrder))
            {
                var block = new BlockDefinition
                {
                    Id = Guid.NewGuid(),
                    TemplateId = template.Id,
                    Name = draftBlock.Block.Name.Trim(),
                    DisplayOrder = draftBlock.Block.DisplayOrder
                };
                connection.Insert(block);
                connection.Insert(new BlockInstance
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.Id,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                });

                foreach (var draftField in draftBlock.Fields.OrderBy(item => item.DisplayOrder))
                {
                    var field = new FieldDefinition
                    {
                        Id = Guid.NewGuid(),
                        BlockDefinitionId = block.Id,
                        Label = draftField.Label.Trim(),
                        FieldType = draftField.FieldType,
                        DisplayOrder = draftField.DisplayOrder,
                        OptionsJson = draftField.OptionsJson
                    };
                    connection.Insert(field);
                    clonedFields.Add(draftField.Id, field.Id);
                }
            }

            foreach (var (draftFieldId, valueJson) in fieldValues)
            {
                connection.Insert(new FieldValue
                {
                    Id = Guid.NewGuid(),
                    EntityRecordId = record.Id,
                    FieldDefinitionId = clonedFields[draftFieldId],
                    ValueJson = valueJson,
                    UpdatedAt = now
                });
            }
        }, cancellationToken);

        return await _getRecordAsync(record.Id, cancellationToken)
            ?? throw new InvalidOperationException("La fiche client enregistrée est introuvable.");
    }
}

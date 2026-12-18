using UltimateManager.Application.Abstractions;
using UltimateManager.Models;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.Services;

/// <summary>
/// MAUI compatibility adapter. It translates Application record read models into
/// the legacy presentation models consumed by existing pages and view models.
/// </summary>
public sealed class SqliteDynamicFormRecordService
{
    private readonly IDynamicFormRecordRepository _repository;

    public SqliteDynamicFormRecordService(IDynamicFormRecordRepository repository) =>
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(
        Guid externalEntityId, CancellationToken cancellationToken = default) =>
        ToPresentation(await _repository.GetRecordForExternalEntityAsync(externalEntityId, cancellationToken));

    public async Task<EntityRecordModel?> GetRecordForExternalEntityAsync(
        Guid externalEntityId, string entityType, CancellationToken cancellationToken = default) =>
        ToPresentation(await _repository.GetRecordForExternalEntityAsync(externalEntityId, entityType, cancellationToken));

    public async Task SaveFieldValueAsync(
        Guid recordId, Guid fieldDefinitionId, string valueJson, CancellationToken cancellationToken = default) =>
        await _repository.SaveFieldValuesAsync(
            recordId, new Dictionary<Guid, string> { [fieldDefinitionId] = valueJson }, cancellationToken);

    public Task SaveFieldValuesAsync(
        Guid recordId, IReadOnlyDictionary<Guid, string> values, CancellationToken cancellationToken = default) =>
        _repository.SaveFieldValuesAsync(recordId, values, cancellationToken);

    public async Task<EntityRecordModel> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        ToPresentation(await _repository.CreateRecordAsync(templateId, cancellationToken))!;

    public async Task<EntityRecordModel> GetOrCreateRecordAsync(
        Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default) =>
        ToPresentation(await _repository.GetOrCreateRecordAsync(externalEntityId, templateId, cancellationToken))!;

    public async Task<EntityRecordModel?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default) =>
        ToPresentation(await _repository.GetRecordAsync(recordId, cancellationToken));

    private static EntityRecordModel? ToPresentation(DynamicFormRecord? record)
    {
        if (record is null)
            return null;

        return new EntityRecordModel
        {
            Record = new EntityRecord
            {
                Id = record.Id,
                WorkspaceId = record.WorkspaceId,
                TemplateId = record.TemplateId,
                ExternalEntityId = record.ExternalEntityId,
                EntityType = record.EntityType,
                CreatedAt = record.CreatedAt,
                UpdatedAt = record.UpdatedAt
            },
            StandaloneFields = (record.StandaloneFields ?? []).Select(field => new StandaloneFieldValueModel
            {
                Definition = new FieldDefinition
                {
                    Id = field.Definition.Id,
                    BlockDefinitionId = Guid.Empty,
                    Label = field.Definition.Label,
                    FieldType = field.Definition.FieldType,
                    DisplayOrder = field.Definition.DisplayOrder,
                    OptionsJson = field.Definition.OptionsJson
                },
                Value = field.Value is null ? null : new FieldValue
                {
                    Id = field.Value.Id,
                    EntityRecordId = record.Id,
                    FieldDefinitionId = field.Value.FieldDefinitionId,
                    ValueJson = field.Value.ValueJson,
                    UpdatedAt = field.Value.UpdatedAt
                }
            }).ToList(),
            Blocks = record.Blocks.Select(block => new BlockInstanceModel
            {
                Block = new BlockInstance
                {
                    Id = block.Id,
                    EntityRecordId = record.Id,
                    BlockDefinitionId = block.BlockDefinitionId,
                    Name = block.Name,
                    DisplayOrder = block.DisplayOrder
                },
                Values = block.Values.Select(value => new FieldValue
                {
                    Id = value.Id,
                    EntityRecordId = record.Id,
                    FieldDefinitionId = value.FieldDefinitionId,
                    ValueJson = value.ValueJson,
                    UpdatedAt = value.UpdatedAt
                }).ToList()
            }).ToList()
        };
    }
}

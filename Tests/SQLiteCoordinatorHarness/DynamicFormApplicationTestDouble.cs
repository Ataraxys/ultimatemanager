using UltimateManager.Application.DynamicForms;
using UltimateManager.Domain.Clients;
using UltimateManager.Domain.DynamicForms;
using UltimateManager.Models.DynamicForms;

namespace UltimateManager.SQLiteCoordinatorHarness;

/// <summary>
/// Focused Application double for the ViewModel harness scenarios that do not
/// need SQLite. It stores real template/record DTOs and applies draft-field ID
/// remapping and value updates rather than returning empty placeholder results.
/// </summary>
internal sealed class DynamicFormApplicationTestDouble : IDynamicFormQueries, IDynamicFormCommands
{
    private readonly Dictionary<Guid, DynamicTemplateDto> _templates = [];
    private readonly Dictionary<Guid, DynamicRecordDto> _records = [];

    public Guid? NextCreatedTemplateId { get; set; }
    public int DraftCreationCalls { get; private set; }
    public int GetOrCreateRecordCalls { get; private set; }
    public Guid? LastSavedRecordId { get; private set; }
    public IReadOnlyDictionary<Guid, string>? LastSavedFieldValues { get; private set; }

    public void Seed(TemplateDefinition template, EntityRecordModel? record = null)
    {
        ArgumentNullException.ThrowIfNull(template);
        var dto = MapTemplate(template);
        _templates[dto.Id] = dto;
        if (record is not null)
        {
            var recordDto = MapRecord(record);
            var recordBlocks = recordDto.Blocks.Select(block => block with
            {
                Fields = dto.Blocks.FirstOrDefault(definition => definition.Id == block.DefinitionId)?.Fields
                    ?? Array.Empty<DynamicFieldDto>()
            }).ToArray();
            _records[recordDto.Id] = recordDto with { TemplateId = dto.Id, Blocks = recordBlocks };
        }
    }

    public Task<IReadOnlyList<DynamicTemplateDto>> GetTemplatesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DynamicTemplateDto>>(_templates.Values
            .Where(item => item.OwnerClientId is null && (item.IsReusable || item.IsSystem))
            .OrderBy(item => item.Name, StringComparer.Ordinal)
            .ToArray());

    public Task<DynamicTemplateDto?> GetTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_templates.GetValueOrDefault(templateId));

    public Task<DynamicRecordDto?> GetRecordForExternalEntityAsync(Guid externalEntityId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_records.Values.FirstOrDefault(item => item.ExternalEntityId == externalEntityId));

    public Task<DynamicRecordDto?> GetRecordAsync(Guid recordId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_records.GetValueOrDefault(recordId));

    public Task<Guid> CreateClientWithDraftAsync(
        Client client,
        IReadOnlyList<DynamicDraftBlockInput> blocks,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(client);
        DraftCreationCalls++;

        var templateId = NextCreatedTemplateId ?? Guid.NewGuid();
        var fieldIds = new Dictionary<Guid, Guid>();
        var templateBlocks = blocks.Select(block => new DynamicBlockDto(
            Guid.NewGuid(),
            block.Name,
            block.DisplayOrder,
            block.Fields.Select(field =>
            {
                var fieldId = Guid.NewGuid();
                fieldIds.Add(field.DraftFieldId, fieldId);
                return new DynamicFieldDto(
                    fieldId,
                    field.LogicalId,
                    field.Label,
                    field.FieldType,
                    field.DisplayOrder,
                    field.OptionsJson);
            }).ToArray())).ToArray();

        var template = new DynamicTemplateDto(
            templateId,
            client.WorkspaceId,
            $"Fiche de {client.Id:N}",
            "Client",
            client.Id,
            false,
            false,
            templateBlocks);
        var recordId = Guid.NewGuid();
        var recordBlocks = templateBlocks.Select(block => new DynamicBlockInstanceDto(
            Guid.NewGuid(),
            block.Id,
            block.Name,
            block.DisplayOrder,
            block.Fields,
            block.Fields
                .Where(field => fieldIds.Any(pair => pair.Value == field.Id && fieldValues.ContainsKey(pair.Key)))
                .Select(field => new DynamicFieldValueDto(
                    field.Id,
                    fieldValues[fieldIds.Single(pair => pair.Value == field.Id).Key]))
                .ToArray())).ToArray();

        _templates[templateId] = template;
        _records[recordId] = new DynamicRecordDto(
            recordId,
            client.Id,
            "Client",
            recordBlocks,
            templateId);
        return Task.FromResult(templateId);
    }

    public Task<Guid> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default)
    {
        GetOrCreateRecordCalls++;
        var existing = _records.Values.FirstOrDefault(item => item.ExternalEntityId == externalEntityId);
        if (existing is not null)
        {
            if (existing.TemplateId != templateId)
                throw new InvalidOperationException("La fiche existante référence un autre template.");
            return Task.FromResult(existing.Id);
        }

        if (!_templates.TryGetValue(templateId, out var template))
            throw new InvalidOperationException("Le template demandé est introuvable.");

        var recordId = Guid.NewGuid();
        _records[recordId] = new DynamicRecordDto(
            recordId,
            externalEntityId,
            template.EntityType,
            template.Blocks.Select(block => new DynamicBlockInstanceDto(
                Guid.NewGuid(),
                block.Id,
                block.Name,
                block.DisplayOrder,
                block.Fields,
                Array.Empty<DynamicFieldValueDto>())).ToArray(),
            templateId);
        return Task.FromResult(recordId);
    }

    public Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default)
    {
        if (!_records.TryGetValue(recordId, out var record))
            throw new InvalidOperationException("La fiche demandée est introuvable.");

        var definedFieldIds = record.Blocks.SelectMany(item => item.Fields).Select(item => item.Id).ToHashSet();
        if (values.Keys.Any(id => !definedFieldIds.Contains(id)))
            throw new InvalidOperationException("Une valeur référence un champ qui n'appartient pas à la fiche.");

        var updatedBlocks = record.Blocks.Select(block => block with
        {
            Values = block.Values
                .Where(value => !values.ContainsKey(value.FieldDefinitionId))
                .Concat(values.Where(pair => block.Fields.Any(field => field.Id == pair.Key))
                    .Select(pair => new DynamicFieldValueDto(pair.Key, pair.Value)))
                .ToArray()
        }).ToArray();
        _records[recordId] = record with { Blocks = updatedBlocks };
        LastSavedRecordId = recordId;
        LastSavedFieldValues = new Dictionary<Guid, string>(values);
        return Task.CompletedTask;
    }

    public Task<DynamicTemplateDto> CreateTemplateAsync(string name, string entityType = "Client", CancellationToken cancellationToken = default) => Unsupported<DynamicTemplateDto>();
    public Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default) => Unsupported();
    public Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid>? clientIds = null, CancellationToken cancellationToken = default) => Unsupported<int>();
    public Task<Guid> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default) => Unsupported<Guid>();
    public Task<DynamicBlockDto> AddBlockAsync(Guid templateId, string name, CancellationToken cancellationToken = default) => Unsupported<DynamicBlockDto>();
    public Task UpdateBlockAsync(Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default) => Unsupported();
    public Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default) => Unsupported();
    public Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default) => Unsupported();
    public Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default) => Unsupported();
    public Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default) => Unsupported();
    public Task<DynamicFieldDto> AddFieldAsync(Guid blockId, string label, FieldType fieldType, string optionsJson = "[]", CancellationToken cancellationToken = default) => Unsupported<DynamicFieldDto>();
    public Task UpdateFieldAsync(Guid fieldId, string label, FieldType fieldType, int displayOrder, string optionsJson, CancellationToken cancellationToken = default) => Unsupported();
    public Task<DynamicTemplateDto> CloneTemplateAsync(Guid sourceTemplateId, string name, bool requireClientOwnedSource = false, CancellationToken cancellationToken = default) => Unsupported<DynamicTemplateDto>();
    public Task<DynamicBlockDto> AddBlockFromTemplateAsync(Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default) => Unsupported<DynamicBlockDto>();
    public Task<DynamicBlockTemplateDto> SaveBlockTemplateAsync(string name, string blockName, IReadOnlyList<DynamicBlockTemplateFieldInput> fields, CancellationToken cancellationToken = default) => Unsupported<DynamicBlockTemplateDto>();

    public Task<IReadOnlyList<DynamicBlockTemplateDto>> GetBlockTemplatesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<DynamicBlockTemplateDto>>(Array.Empty<DynamicBlockTemplateDto>());

    private static Task Unsupported() => throw new NotSupportedException("Cette opération n'est pas utilisée par ce scénario mémoire.");
    private static Task<T> Unsupported<T>() => throw new NotSupportedException("Cette opération n'est pas utilisée par ce scénario mémoire.");

    private static DynamicTemplateDto MapTemplate(TemplateDefinition template) => new(
        template.Template.Id,
        template.Template.WorkspaceId,
        template.Template.Name,
        template.Template.EntityType,
        template.Template.OwnerClientId,
        template.Template.IsSystem,
        template.Template.IsReusable,
        template.Blocks.Select(block => new DynamicBlockDto(
            block.Block.Id,
            block.Block.Name,
            block.Block.DisplayOrder,
            block.Fields.Select(field => new DynamicFieldDto(
                field.Id,
                field.LogicalId,
                field.Label,
                field.FieldType,
                field.DisplayOrder,
                field.OptionsJson)).ToArray())).ToArray());

    private static DynamicRecordDto MapRecord(EntityRecordModel record) => new(
        record.Record.Id,
        record.Record.ExternalEntityId,
        record.Record.EntityType,
        record.Blocks.Select(block => new DynamicBlockInstanceDto(
            block.Block.Id,
            block.Block.BlockDefinitionId,
            block.Block.Name,
            block.Block.DisplayOrder,
            Array.Empty<DynamicFieldDto>(),
            block.Values.Select(value => new DynamicFieldValueDto(value.FieldDefinitionId, value.ValueJson)).ToArray())).ToArray(),
        record.Record.TemplateId);
}
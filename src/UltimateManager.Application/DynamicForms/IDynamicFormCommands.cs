using UltimateManager.Domain.DynamicForms;
using UltimateManager.Domain.Clients;

namespace UltimateManager.Application.DynamicForms;

/// <summary>
/// Write operations for dynamic form records. The contract accepts only application
/// primitives and never exposes SQLite or presentation models.
/// </summary>
public interface IDynamicFormCommands
{
    Task<DynamicTemplateDto> CreateTemplateAsync(
        string name,
        string entityType = "Client",
        CancellationToken cancellationToken = default);

    Task DeleteTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);

    /// <summary>Applies a reusable Client template to all clients when clientIds is null, otherwise to the selected clients.</summary>
    Task<int> ApplyTemplateToClientsAsync(Guid templateId, IReadOnlyCollection<Guid>? clientIds = null, CancellationToken cancellationToken = default);

    Task<Guid> CreateRecordAsync(Guid templateId, CancellationToken cancellationToken = default);

    Task<Guid> CreateClientWithDraftAsync(
        Client client,
        IReadOnlyList<DynamicDraftBlockInput> blocks,
        IReadOnlyDictionary<Guid, string> fieldValues,
        CancellationToken cancellationToken = default);

    Task<Guid> GetOrCreateRecordAsync(Guid externalEntityId, Guid templateId, CancellationToken cancellationToken = default);

    Task<DynamicBlockDto> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default);

    Task UpdateBlockAsync(Guid blockId, string name, int displayOrder, CancellationToken cancellationToken = default);
    Task DeleteBlockAsync(Guid blockId, CancellationToken cancellationToken = default);
    Task DeleteFieldAsync(Guid fieldId, CancellationToken cancellationToken = default);
    Task MoveBlockAsync(Guid templateId, Guid blockId, int offset, CancellationToken cancellationToken = default);
    Task MoveFieldAsync(Guid blockId, Guid fieldId, int offset, CancellationToken cancellationToken = default);

    Task<DynamicFieldDto> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        string optionsJson = "[]",
        CancellationToken cancellationToken = default);

    Task UpdateFieldAsync(
        Guid fieldId,
        string label,
        FieldType fieldType,
        int displayOrder,
        string optionsJson,
        CancellationToken cancellationToken = default);

    Task<DynamicTemplateDto> CloneTemplateAsync(
        Guid sourceTemplateId,
        string name,
        bool requireClientOwnedSource = false,
        CancellationToken cancellationToken = default);

    Task<DynamicBlockDto> AddBlockFromTemplateAsync(
        Guid templateId, Guid blockTemplateId, CancellationToken cancellationToken = default);

    Task<DynamicBlockTemplateDto> SaveBlockTemplateAsync(
        string name,
        string blockName,
        IReadOnlyList<DynamicBlockTemplateFieldInput> fields,
        CancellationToken cancellationToken = default);

    Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default);
}

using UltimateManager.Domain.DynamicForms;

namespace UltimateManager.Application.DynamicForms;

/// <summary>
/// Write operations for dynamic form records. The contract accepts only application
/// primitives and never exposes SQLite or presentation models.
/// </summary>
public interface IDynamicFormCommands
{
    Task<DynamicBlockDto> AddBlockAsync(
        Guid templateId,
        string name,
        CancellationToken cancellationToken = default);

    Task<DynamicFieldDto> AddFieldAsync(
        Guid blockId,
        string label,
        FieldType fieldType,
        string optionsJson = "[]",
        CancellationToken cancellationToken = default);

    Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default);
}

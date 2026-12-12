namespace UltimateManager.Application.DynamicForms;

/// <summary>
/// Write operations for dynamic form records. The contract accepts only application
/// primitives and never exposes SQLite or presentation models.
/// </summary>
public interface IDynamicFormCommands
{
    Task SaveFieldValuesAsync(
        Guid recordId,
        IReadOnlyDictionary<Guid, string> values,
        CancellationToken cancellationToken = default);
}

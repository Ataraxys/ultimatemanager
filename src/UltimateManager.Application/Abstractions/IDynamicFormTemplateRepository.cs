namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Owns persistence operations for generic dynamic-form templates.
/// The contract uses application read models and contains no SQLite or MAUI types.
/// Implementations must enforce the active workspace boundary.
/// </summary>
public interface IDynamicFormTemplateRepository
{
    Task<DynamicFormTemplate> CreateAsync(
        string name,
        string entityType,
        CancellationToken cancellationToken = default);

    Task<DynamicFormTemplate> CloneAsync(
        Guid sourceTemplateId,
        string name,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        Guid templateId,
        CancellationToken cancellationToken = default);
}

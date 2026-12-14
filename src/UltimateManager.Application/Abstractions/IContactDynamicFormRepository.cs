namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Persists Contact-specific dynamic-form invariants without exposing SQLite or MAUI models.
/// </summary>
public interface IContactDynamicFormRepository
{
    Task EnsureRecordTemplateExistsAsync(Guid recordId, CancellationToken cancellationToken = default);
}

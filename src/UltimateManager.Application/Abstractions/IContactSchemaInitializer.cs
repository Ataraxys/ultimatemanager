namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Initializes the active workspace's persistence schema before workspace data is accessed.
/// The application host depends on this port; database migration mechanics stay in Infrastructure.
/// </summary>
public interface IContactSchemaInitializer
{
    Task EnsureInitializedAsync(CancellationToken cancellationToken = default);
}

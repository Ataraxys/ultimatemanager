namespace UltimateManager.Application.Abstractions;

/// <summary>
/// Provides idempotent, workspace-scoped initialization for built-in Contact dynamic forms.
/// The application host depends on this port; persistence and seed mechanics stay in Infrastructure.
/// </summary>
public interface IContactDynamicFormBootstrapper
{
    Task EnsureInitializedAsync(CancellationToken cancellationToken = default);

    Task EnsureMeetingsObjectAsync(Guid templateId, CancellationToken cancellationToken = default);
}

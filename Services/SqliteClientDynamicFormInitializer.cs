using UltimateManager.Application.Abstractions;
using UltimateManager.Infrastructure.Persistence.Contacts;

namespace UltimateManager.Services;

/// <summary>
/// Transitional MAUI facade for per-workspace contact dynamic-form bootstrap.
/// Persistence and idempotent seed operations are owned by Infrastructure.
/// </summary>
internal sealed class SqliteClientDynamicFormInitializer
{
    private readonly Func<CancellationToken, Task> _ensureGenericInitialized;
    private readonly SqliteContactDynamicFormBootstrapper _bootstrapper;
    private readonly Task _initializationTask;

    public SqliteClientDynamicFormInitializer(
        ISqliteDatabase database,
        IWorkspaceContext workspaceContext,
        Func<CancellationToken, Task> ensureGenericInitialized)
    {
        _ensureGenericInitialized = ensureGenericInitialized ?? throw new ArgumentNullException(nameof(ensureGenericInitialized));
        _bootstrapper = new SqliteContactDynamicFormBootstrapper(database, workspaceContext);
        _initializationTask = InitializeCoreAsync();
    }

    internal async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _ensureGenericInitialized(cancellationToken);
        await _initializationTask.WaitAsync(cancellationToken);
    }

    internal Task EnsureClientTableAsync(CancellationToken cancellationToken = default) =>
        _ensureGenericInitialized(cancellationToken);

    internal async Task EnsureMeetingsObjectAsync(Guid templateId)
    {
        await _ensureGenericInitialized(CancellationToken.None);
        await _bootstrapper.EnsureMeetingsObjectAsync(templateId);
    }

    private async Task InitializeCoreAsync()
    {
        await _ensureGenericInitialized(CancellationToken.None);
        await _bootstrapper.EnsureInitializedAsync();
    }
}

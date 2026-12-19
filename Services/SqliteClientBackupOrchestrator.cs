namespace UltimateManager.Services;

/// <summary>
/// SQLite is the canonical local persistence store. A complete portable
/// backup is generated only when the user explicitly exports it from Home.
/// This adapter remains registered for compatibility with existing service
/// constructors, but deliberately performs no full-directory serialization
/// after individual contact writes.
/// </summary>
public interface IClientBackupOrchestrator
{
    Task SaveAfterChangeAsync(CancellationToken cancellationToken = default);
}

internal sealed class SqliteClientBackupOrchestrator : IClientBackupOrchestrator
{
    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.CompletedTask;
    }
}

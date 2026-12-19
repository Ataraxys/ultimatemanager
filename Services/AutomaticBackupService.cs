namespace UltimateManager.Services;

/// <summary>
/// SQLite is the automatic persistence layer. Building a complete portable
/// archive is an explicit user action from the home screen, not background work
/// after every edit.
/// </summary>
public sealed class AutomaticBackupService : IAutomaticBackupService
{
    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Data mutations have already been committed to SQLite by their repositories.
        // CompleteBackupService.CreateAndShareAsync remains the explicit export path.
        return Task.CompletedTask;
    }
}

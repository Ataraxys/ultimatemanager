namespace UltimateManager.Services;

public sealed class AutomaticBackupService(ICompleteBackupService completeBackupService) : IAutomaticBackupService
{
    private readonly ICompleteBackupService _completeBackupService = completeBackupService;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Automatic backups remain in the app's private storage. Sharing is an
            // explicit user action and must never be triggered by an ordinary edit.
            await _completeBackupService.CreateAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }
}

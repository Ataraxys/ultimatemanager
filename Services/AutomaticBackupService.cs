using Microsoft.Extensions.Logging;

namespace UltimateManager.Services;

public sealed class AutomaticBackupService(
    ICompleteBackupService completeBackupService,
    ILogger<AutomaticBackupService> logger) : IAutomaticBackupService
{
    private readonly ICompleteBackupService _completeBackupService = completeBackupService;
    private readonly ILogger<AutomaticBackupService> _logger = logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            // Automatic backups remain in the app's private storage. Sharing is an
            // explicit user action and must never be triggered by an ordinary edit.
            try
            {
                await _completeBackupService.CreateAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                // A background backup is secondary to the SQLite mutation that
                // has already completed. Never report a successful edit as failed
                // merely because an older document attachment cannot be archived.
                _logger.LogError(exception, "Automatic backup failed after a persisted change.");
            }
        }
        finally
        {
            _gate.Release();
        }
    }
}

using Microsoft.Extensions.Logging;

namespace UltimateManager.Services;

/// <summary>
/// Coalesces bursts of persisted changes into one complete backup. Callers still
/// await the backup covering their change; a later change during archive creation
/// schedules one additional snapshot after the quiet period.
/// </summary>
public sealed class AutomaticBackupService(
    ICompleteBackupService completeBackupService,
    ILogger<AutomaticBackupService> logger) : IAutomaticBackupService
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromMilliseconds(750);
    private readonly ICompleteBackupService _completeBackupService = completeBackupService;
    private readonly ILogger<AutomaticBackupService> _logger = logger;
    private readonly object _sync = new();
    private Task? _pendingBackup;
    private long _changeVersion;

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        Task backupTask;
        lock (_sync)
        {
            _changeVersion++;
            _pendingBackup ??= ProcessPendingChangesAsync();
            backupTask = _pendingBackup;
        }

        // A caller may stop waiting without cancelling the shared backup needed
        // by other callers or by changes already committed to SQLite.
        return backupTask.WaitAsync(cancellationToken);
    }

    private async Task ProcessPendingChangesAsync()
    {
        while (true)
        {
            long observedVersion;
            lock (_sync)
                observedVersion = _changeVersion;

            await Task.Delay(QuietPeriod).ConfigureAwait(false);

            lock (_sync)
            {
                if (observedVersion != _changeVersion)
                    continue;
            }

            try
            {
                // Automatic backups remain in private app storage. Sharing is
                // always an explicit user action.
                await _completeBackupService.CreateAsync().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                // A background backup is secondary to the SQLite mutation that
                // has already completed. Do not report a persisted edit as failed.
                _logger.LogError(exception, "Automatic backup failed after a persisted change.");
            }

            lock (_sync)
            {
                if (observedVersion != _changeVersion)
                    continue;

                _pendingBackup = null;
                return;
            }
        }
    }
}

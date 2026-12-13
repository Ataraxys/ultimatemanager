using Microsoft.Extensions.Logging;
using UltimateManager.Application.Backups;

namespace UltimateManager.Services;

/// <summary>
/// Coalesces frequent edits into one background backup. Automatic backups must never
/// open platform share UI or hold up a page save.
/// </summary>
public sealed class AutomaticBackupService(
    ICompleteBackupService completeBackupService,
    ILogger<AutomaticBackupService> logger) : IAutomaticBackupService, IDisposable
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(2);
    private readonly ICompleteBackupService _completeBackupService = completeBackupService;
    private readonly ILogger<AutomaticBackupService> _logger = logger;
    private readonly object _sync = new();
    private CancellationTokenSource? _scheduledBackup;
    private bool _disposed;

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CancellationTokenSource scheduled;
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            _scheduledBackup?.Cancel();
            _scheduledBackup?.Dispose();

            scheduled = new CancellationTokenSource();
            _scheduledBackup = scheduled;
        }

        // Intentionally fire-and-forget: RunScheduledBackupAsync observes and logs
        // every failure. The persisted SQLite transaction has already completed.
        _ = RunScheduledBackupAsync(scheduled);
        return Task.CompletedTask;
    }

    private async Task RunScheduledBackupAsync(CancellationTokenSource scheduled)
    {
        try
        {
            await Task.Delay(QuietPeriod, scheduled.Token).ConfigureAwait(false);
            await _completeBackupService.CreateAsync(scheduled.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (scheduled.IsCancellationRequested)
        {
            // A newer change has superseded this backup.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "La sauvegarde automatique UltimateManager a échoué.");
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_scheduledBackup, scheduled))
                {
                    _scheduledBackup = null;
                }
            }

            scheduled.Dispose();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _scheduledBackup?.Cancel();
            _scheduledBackup?.Dispose();
            _scheduledBackup = null;
        }
    }
}

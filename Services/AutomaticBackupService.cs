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
    private static readonly TimeSpan[] RetryDelays =
    [
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5)
    ];
    private const int MaxAttempts = 3;
    private readonly ICompleteBackupService _completeBackupService = completeBackupService;
    private readonly ILogger<AutomaticBackupService> _logger = logger;
    private readonly object _sync = new();
    private CancellationTokenSource? _scheduledBackup;
    private bool _disposed;

    /// <summary>
    /// Queues a backup after a persisted change. The caller token is intentionally
    /// not used: cancellation after a successful write must not suppress its backup.
    /// </summary>
    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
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

    private async Task CreateWithRetryAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; attempt < MaxAttempts; attempt++)
        {
            try
            {
                await _completeBackupService.CreateAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Échec de la sauvegarde automatique UltimateManager (tentative {Attempt}/{MaxAttempts}). Nouvelle tentative programmée.",
                    attempt,
                    MaxAttempts);
                await Task.Delay(RetryDelays[attempt - 1], cancellationToken).ConfigureAwait(false);
            }
        }

        // The final attempt is deliberately not swallowed: the caller logs the
        // terminal failure, while cancellation still stops the retry sequence.
        await _completeBackupService.CreateAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RunScheduledBackupAsync(CancellationTokenSource scheduled)
    {
        try
        {
            await Task.Delay(QuietPeriod, scheduled.Token).ConfigureAwait(false);
            await CreateWithRetryAsync(scheduled.Token).ConfigureAwait(false);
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

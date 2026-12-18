using Microsoft.Extensions.Logging;

namespace UltimateManager.Services;

/// <summary>
/// Coalesces local archive generation after successful SQLite changes.
/// Cloud publication is deliberately handled by a separate provider so that
/// a missing network connection can never block contact editing.
/// </summary>
public sealed class AutomaticBackupService : IAutomaticBackupService
{
    private static readonly TimeSpan QuietPeriod = TimeSpan.FromSeconds(2);
    private readonly ICompleteBackupService _completeBackupService;
    private readonly ILogger<AutomaticBackupService> _logger;
    private readonly object _sync = new();
    private readonly SemaphoreSlim _backupGate = new(1, 1);
    private CancellationTokenSource? _pendingCancellation;
    private long _changeVersion;

    public AutomaticBackupService(
        ICompleteBackupService completeBackupService,
        ILogger<AutomaticBackupService> logger)
    {
        _completeBackupService = completeBackupService ?? throw new ArgumentNullException(nameof(completeBackupService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        // The SQLite write has already succeeded. Once queued, the backup should
        // survive cancellation of the caller that reported the change.
        cancellationToken.ThrowIfCancellationRequested();

        CancellationTokenSource next;
        lock (_sync)
        {
            _changeVersion++;
            _pendingCancellation?.Cancel();
            next = new CancellationTokenSource();
            _pendingCancellation = next;
        }

        _ = CreateAfterQuietPeriodAsync(next);
        return Task.CompletedTask;
    }

    private async Task CreateAfterQuietPeriodAsync(CancellationTokenSource pending)
    {
        try
        {
            // Only the quiet-period wait is cancellable. A newer edit supersedes
            // this pending snapshot, but must not interrupt an archive already
            // being written to disk.
            await Task.Delay(QuietPeriod, pending.Token);
            await _backupGate.WaitAsync(pending.Token);
            try
            {
                lock (_sync)
                {
                    if (pending.IsCancellationRequested ||
                        !ReferenceEquals(_pendingCancellation, pending))
                    {
                        return;
                    }
                }

                await _completeBackupService.CreateAsync(CancellationToken.None);
                _logger.LogInformation("La sauvegarde locale UltimateManager a été actualisée.");
            }
            finally
            {
                _backupGate.Release();
            }
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested)
        {
            // A newer contact change superseded the pending snapshot. Its own
            // debounce task will create an archive containing the latest data.
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Impossible d’actualiser la sauvegarde locale UltimateManager.");
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_pendingCancellation, pending))
                    _pendingCancellation = null;
            }

            pending.Dispose();
        }
    }
}

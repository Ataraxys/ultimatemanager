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
    private CancellationTokenSource? _pendingCancellation;

    public AutomaticBackupService(
        ICompleteBackupService completeBackupService,
        ILogger<AutomaticBackupService> logger)
    {
        _completeBackupService = completeBackupService ?? throw new ArgumentNullException(nameof(completeBackupService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task SaveAfterChangeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CancellationTokenSource next;
        lock (_sync)
        {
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
            await Task.Delay(QuietPeriod, pending.Token);
            await _completeBackupService.CreateAsync(pending.Token);
            _logger.LogInformation("La sauvegarde locale UltimateManager a été actualisée.");
        }
        catch (OperationCanceledException) when (pending.IsCancellationRequested)
        {
            // A newer contact change superseded this snapshot. The newer request
            // will generate one archive after the user stops editing.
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

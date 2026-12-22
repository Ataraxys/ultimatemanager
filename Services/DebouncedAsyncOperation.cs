namespace UltimateManager.Services;

/// <summary>
/// Runs only the latest scheduled asynchronous operation after a quiet period.
/// Each invocation owns and disposes its cancellation source after it completes.
/// </summary>
public sealed class DebouncedAsyncOperation
{
    private readonly object _sync = new();
    private CancellationTokenSource? _current;
    private Task? _currentExecution;

    public Task ScheduleAsync(
        Func<CancellationToken, Task> operation,
        TimeSpan delay)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (delay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(delay));

        var next = new CancellationTokenSource();
        CancellationTokenSource? previous;
        Task execution;
        lock (_sync)
        {
            previous = _current;
            _current = next;
            execution = ExecuteAsync(next, operation, delay);
            _currentExecution = execution;
        }

        CancelSafely(previous);
        return execution;
    }

    public void Cancel()
    {
        CancellationTokenSource? current;
        lock (_sync)
        {
            current = _current;
            _current = null;
            _currentExecution = null;
        }

        CancelSafely(current);
    }

    /// <summary>
    /// Cancels the scheduled operation and waits for it to finish before returning.
    /// This is used before an explicit flush so a delayed save cannot overlap it.
    /// </summary>
    public async Task CancelAsync()
    {
        CancellationTokenSource? current;
        Task? execution;
        lock (_sync)
        {
            current = _current;
            execution = _currentExecution;
            _current = null;
            _currentExecution = null;
        }

        CancelSafely(current);
        if (execution is not null)
        {
            try
            {
                await execution;
            }
            catch (OperationCanceledException)
            {
                // A cancelled operation has completed; callers can now safely flush.
            }
        }
    }

    private static void CancelSafely(CancellationTokenSource? source)
    {
        if (source is null)
            return;

        try
        {
            source.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // The previous operation may have completed between replacement and cancellation.
        }
    }

    private async Task ExecuteAsync(
        CancellationTokenSource source,
        Func<CancellationToken, Task> operation,
        TimeSpan delay)
    {
        var token = source.Token;
        try
        {
            await Task.Yield();
            await Task.Delay(delay, token);
            lock (_sync)
            {
                if (!ReferenceEquals(_current, source))
                    return;
            }

            token.ThrowIfCancellationRequested();
            await operation(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // Replaced or explicitly cancelled before completion.
        }
        finally
        {
            lock (_sync)
            {
                if (ReferenceEquals(_current, source))
                {
                    _current = null;
                    _currentExecution = null;
                }
            }

            source.Dispose();
        }
    }
}

namespace UltimateManager.Services;

/// <summary>
/// Runs only the latest scheduled asynchronous operation after a quiet period.
/// Each invocation owns and disposes its cancellation source after it completes.
/// </summary>
public sealed class DebouncedAsyncOperation
{
    private readonly object _sync = new();
    private CancellationTokenSource? _current;

    public Task ScheduleAsync(
        Func<CancellationToken, Task> operation,
        TimeSpan delay)
    {
        ArgumentNullException.ThrowIfNull(operation);
        if (delay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(delay));

        var next = new CancellationTokenSource();
        CancellationTokenSource? previous;
        lock (_sync)
        {
            previous = _current;
            _current = next;
        }

        CancelSafely(previous);
        return ExecuteAsync(next, operation, delay);
    }

    public void Cancel()
    {
        CancellationTokenSource? current;
        lock (_sync)
        {
            current = _current;
            _current = null;
        }

        CancelSafely(current);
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
                    _current = null;
            }

            source.Dispose();
        }
    }
}

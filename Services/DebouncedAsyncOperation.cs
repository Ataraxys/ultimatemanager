namespace UltimateManager.Services;

/// <summary>
/// Runs only the latest scheduled asynchronous operation after a quiet period.
/// Each invocation owns and disposes its cancellation source after it completes.
/// </summary>
public sealed class DebouncedAsyncOperation
{
    private readonly object _sync = new();
    private CancellationTokenSource? _current;
    private bool _isCancelled;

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
            _isCancelled = false;
        }

        previous?.Cancel();
        return ExecuteAsync(next, operation, delay);
    }

    public void Cancel()
    {
        CancellationTokenSource? current;
        lock (_sync)
        {
            current = _current;
            _current = null;
            _isCancelled = true;
        }

        current?.Cancel();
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
                if (_isCancelled || !ReferenceEquals(_current, source))
                    return;
            }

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

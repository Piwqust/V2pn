namespace ServiceLib;

/// <summary>
/// V2pn: callers that asked for a check while one was already running wait here for the check that follows it, and get
/// its result. They used to get "nothing" at once: after the computer woke, the network handler asked for a check, was
/// told one was running (it had started on the old network), and so never saw a result to decide on whether the core
/// needed a restart.
/// </summary>
public sealed class V2pnCheckWaiters<T> where T : class
{
    private readonly object _gate = new();
    private TaskCompletionSource<T?>? _done;

    /// <summary>The result of the check that follows; null when none came within <paramref name="limit"/>.</summary>
    public async Task<T?> WaitAsync(TimeSpan limit)
    {
        TaskCompletionSource<T?> done;
        lock (_gate)
        {
            done = _done ??= new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        try
        {
            return await done.Task.WaitAsync(limit);
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>A check ended: everyone waiting gets its result (null when it was dropped).</summary>
    public void Complete(T? result)
    {
        TaskCompletionSource<T?>? done;
        lock (_gate)
        {
            done = _done;
            _done = null;
        }
        done?.TrySetResult(result);
    }
}

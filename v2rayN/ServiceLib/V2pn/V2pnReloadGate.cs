namespace ServiceLib;

/// <summary>
/// V2pn: one reload of the connection runs at a time, and every request is answered. A request that comes while a reload
/// runs does not wait for it and does not start a second one beside it: the running reload goes once more, in the same
/// hold, after it ends, so the core is stopped and started once for any number of requests that came meanwhile.
/// The earlier way released the lock and then called Reload() for what had come in; that call counted itself as a
/// request, so a request in the gap between the two made a third pass. Each pass stops the core and the internet with it.
/// </summary>
public sealed class V2pnReloadGate
{
    private int _requests;
    private readonly SemaphoreSlim _hold = new(1, 1);

    /// <summary>How many requests have been counted; a change since a moment ago means a request came in.</summary>
    public int Requests => Volatile.Read(ref _requests);

    /// <summary>A reload is running.</summary>
    public bool Busy => _hold.CurrentCount == 0;

    /// <summary>Counts a request. Call <see cref="RunAsync"/> after it to have it answered.</summary>
    public void Request() => Interlocked.Increment(ref _requests);

    // A delayed crash recovery must not queue a second restart over a new user request.
    internal bool TryRequestRecovery(int observed) =>
        Interlocked.CompareExchange(ref _requests, unchecked(observed + 1), observed) == observed;

    /// <summary>
    /// Runs <paramref name="reload"/> for the requests counted so far, unless a reload is running already: that one then
    /// answers them (and this call returns at once). A reload that throws is reported to <paramref name="failed"/> and the
    /// requests are still answered by the next pass, if any came in.
    /// </summary>
    public async Task RunAsync(Func<Task> reload, Action<Exception>? failed = null)
    {
        while (await _hold.WaitAsync(0))
        {
            var seen = 0;
            try
            {
                do
                {
                    seen = Volatile.Read(ref _requests);
                    try
                    {
                        await reload();
                    }
                    catch (Exception ex)
                    {
                        failed?.Invoke(ex);
                    }
                }
                while (Volatile.Read(ref _requests) != seen);
            }
            finally
            {
                _hold.Release();
            }
            // Read after the release: a request counted later either is seen here or finds the lock free.
            if (Volatile.Read(ref _requests) == seen)
            {
                return;
            }
        }
    }

    /// <summary>Waits until no reload is running, the passes that were asked for meanwhile included.</summary>
    public async Task WhenIdleAsync()
    {
        await _hold.WaitAsync();
        _hold.Release();
    }
}

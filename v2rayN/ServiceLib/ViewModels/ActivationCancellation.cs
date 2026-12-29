namespace ServiceLib.ViewModels;

// Deactivation cancels the refresh loop even when the view is opened and closed in one frame.
internal sealed class ActivationCancellation : IDisposable
{
    private readonly CancellationTokenSource _source = new();
    public CancellationToken Token => _source.Token;
    private int _disposed;

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { _source.Cancel(); }
        finally { _source.Dispose(); }
    }
}

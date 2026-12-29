namespace ServiceLib;

// Process.Exited can run between StartAsync and CoreManager attaching its handler.
// Keep the first exit for a late observer. Stop and Dispose suppress delivery, even
// when they happen after an early exit but before the connection adopts the process.
internal sealed class V2pnExitSignal
{
    private readonly Lock _gate = new();
    private Action<int>? _handlers;
    private int? _code;
    private volatile bool _stopping;
    internal bool StopRequested => _stopping;

    internal event Action<int>? Exited
    {
        add
        {
            int code;
            lock (_gate)
            {
                if (_stopping) return;
                if (_code is not int exit)
                {
                    _handlers += value;
                    return;
                }
                code = exit;
            }
            value?.Invoke(code);
        }
        remove { lock (_gate) { _handlers -= value; } }
    }

    internal void RequestStop()
    {
        lock (_gate)
        {
            _stopping = true;
            _handlers = null;
        }
    }

    internal void Report(int code)
    {
        Action<int>? notify;
        lock (_gate)
        {
            if (_stopping || _code != null) return;
            _code = code;
            notify = _handlers;
            _handlers = null;
        }
        notify?.Invoke(code);
    }
}

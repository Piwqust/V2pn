namespace v2rayN.Desktop.Common;

internal sealed class UiErrorBurst
{
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan NoticeInterval = TimeSpan.FromSeconds(5);
    private readonly Queue<TimeSpan> _errors = new();
    private TimeSpan? _lastNotice;
    private (Type Type, string Message, string? Stack)? _lastError;
    private int _repeated;
    private bool _quitting;

    public (bool Notify, bool Quit, int Repeated) Record(Exception error, TimeSpan now)
    {
        if (_quitting)
        {
            return default;
        }
        while (_errors.TryPeek(out var first) && now - first >= Window)
        {
            _errors.Dequeue();
        }
        var signature = (error.GetType(), error.Message, error.StackTrace);
        _repeated = _errors.Count > 0 && _lastError == signature ? _repeated + 1 : 1;
        _lastError = signature;
        _errors.Enqueue(now);
        if (_errors.Count >= 20)
        {
            _quitting = true;
            return (false, true, _repeated);
        }

        var notify = _lastNotice is not { } last || now - last >= NoticeInterval;
        if (notify)
        {
            _lastNotice = now;
        }
        return (notify, false, _repeated);
    }
}

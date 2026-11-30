using System.Net.NetworkInformation;

namespace ServiceLib;

/// <summary>
/// V2pn: after the computer wakes or its network changes (Wi-Fi to a hotspot, a cable back), the running
/// connection is checked again. A burst of events (an adapter going down, two addresses coming up) ends in
/// one check, made once the network has been quiet for a moment. Wake-up is seen as a gap in a timer that
/// ticks every few seconds: timers do not run while the computer sleeps, on any system.
/// </summary>
public sealed class V2pnNetworkWatch : IDisposable
{
    public static readonly TimeSpan DefaultQuiet = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan WakeGap = TimeSpan.FromSeconds(30);

    private readonly Func<string, Task> _settled;
    private readonly TimeSpan _quiet;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _running = new(1, 1);
    private readonly object _gate = new();
    private CancellationTokenSource? _pending;
    private string _reason = string.Empty;
    private Timer? _timer;
    private DateTime _lastTick;
    private bool _subscribed;
    private bool _disposed;

    /// <param name="settled">Runs once per burst, with the first reason of the burst.</param>
    public V2pnNetworkWatch(Func<string, Task> settled, TimeSpan? quiet = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        _settled = settled;
        _quiet = quiet ?? DefaultQuiet;
        _delay = delay ?? Task.Delay;
        _lastTick = DateTime.UtcNow;
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _subscribed)
            {
                return;
            }
            NetworkChange.NetworkAddressChanged += OnAddressChanged;
            NetworkChange.NetworkAvailabilityChanged += OnAvailabilityChanged;
            _subscribed = true;
            _lastTick = DateTime.UtcNow;
            _timer = new Timer(_ => CheckForWake(DateTime.UtcNow), null, Tick, Tick);
        }
    }

    private void OnAddressChanged(object? sender, EventArgs e) => Signal("network address changed");

    private void OnAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e) =>
        Signal(e.IsAvailable ? "network is back" : "network lost");

    /// <summary>Called by the tick timer; a gap far longer than the tick means the computer slept.</summary>
    internal void CheckForWake(DateTime now)
    {
        TimeSpan gap;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            gap = now - _lastTick;
            _lastTick = now;
        }
        if (gap > WakeGap)
        {
            Signal($"woke after {gap.TotalMinutes:0} min");
        }
    }

    /// <summary>Starts or restarts the quiet period; the check runs when no new event came during it.</summary>
    public void Signal(string reason) => _ = SignalAsync(reason);

    internal Task SignalAsync(string reason)
    {
        CancellationTokenSource? previous;
        CancellationTokenSource next;
        CancellationToken token;
        lock (_gate)
        {
            if (_disposed)
            {
                return Task.CompletedTask;
            }
            previous = _pending;
            if (previous == null)
            {
                _reason = reason;
            }
            next = _pending = new CancellationTokenSource();
            token = next.Token;
        }
        CancelPending(previous);
        return RunAfterQuietAsync(next, token);
    }

    private async Task RunAfterQuietAsync(CancellationTokenSource source, CancellationToken token)
    {
        string reason;
        bool isCurrent;
        try
        {
            await _delay(_quiet, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            lock (_gate)
            {
                reason = _reason;
                isCurrent = ReferenceEquals(_pending, source);
                if (isCurrent)
                {
                    _pending = null;
                    source.Dispose();
                }
            }
        }
        if (!isCurrent)
        {
            return;
        }

        // A check still running from the previous burst finishes first; this one then reflects the newest network.
        await _running.WaitAsync();
        try
        {
            Task check;
            lock (_gate)
            {
                if (_disposed)
                {
                    return;
                }
                check = _settled(reason);
            }
            await check;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnNetworkWatch), ex);
        }
        finally
        {
            _running.Release();
        }
    }

    public void Dispose()
    {
        CancellationTokenSource? pending;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            if (_subscribed)
            {
                NetworkChange.NetworkAddressChanged -= OnAddressChanged;
                NetworkChange.NetworkAvailabilityChanged -= OnAvailabilityChanged;
            }
            _timer?.Dispose();
            pending = _pending;
            _pending = null;
        }
        CancelPending(pending);
    }

    private static void CancelPending(CancellationTokenSource? source)
    {
        using (source)
        {
            source?.Cancel();
        }
    }
}

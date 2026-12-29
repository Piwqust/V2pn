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
    private readonly object _gate = new();
    private bool _checking;
    private bool _followUp;
    private string _followUpReason = string.Empty;
    private CancellationTokenSource? _pending;
    private string _reason = string.Empty;
    private Timer? _timer;
    private DateTime _lastTick;
    private DateTime _lastSignal;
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
            // Windows can deliver the adapter event before the first timer tick after sleep. That event
            // already started a check for this wake (possibly still waiting for the route). Don't queue
            // another, but keep listening for later adapter changes and never suppress a wake on its own.
            if (WakeAlreadySignalled(now, gap, _lastSignal))
            {
                return;
            }
        }
        if (gap > WakeGap)
        {
            Signal($"woke after {gap.TotalMinutes:0} min");
        }
    }

    internal static bool WakeAlreadySignalled(DateTime now, TimeSpan gap, DateTime signal) =>
        gap > WakeGap && signal > now - gap + WakeGap && signal <= now && now - signal <= TimeSpan.FromSeconds(20);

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
            _lastSignal = DateTime.UtcNow;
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

        // A check still running from the previous burst started on the network that is gone. It finishes first, and one
        // more follows it for the newest network: any number of bursts that end meanwhile share that one check. They
        // used to queue a check each, and every check that failed could ask for a restart of the core.
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }
            if (_checking)
            {
                _followUp = true;
                _followUpReason = reason;
                return;
            }
            _checking = true;
        }

        var next = reason;
        while (true)
        {
            try
            {
                await _settled(next);
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(V2pnNetworkWatch), ex);
            }
            lock (_gate)
            {
                if (_disposed || !_followUp)
                {
                    _checking = false;
                    return;
                }
                _followUp = false;
                next = _followUpReason;
            }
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

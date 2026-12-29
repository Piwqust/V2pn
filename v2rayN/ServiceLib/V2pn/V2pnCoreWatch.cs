namespace ServiceLib;

public enum EV2pnCoreState
{
    Stopped,
    Starting,
    Running,
    Restarting,
    Failed,
}

/// <summary>What is known about why the core did not start; only causes V2pn has seen itself.</summary>
public enum EV2pnFailureCause
{
    Unknown,

    /// <summary>Another program answers on the local port.</summary>
    PortBusy,
}

/// <summary>Why V2pn switched itself off.</summary>
public enum EV2pnFailure
{
    None,

    /// <summary>The core did not start: no core file, a config it rejects, a busy port.</summary>
    StartFailed,

    /// <summary>The core started and then kept exiting, restart after restart.</summary>
    KeepsStopping,
}

/// <summary>
/// What the core process is actually doing. v2rayN shows the mode the user picked, so a core that never
/// started or died later still reads as connected while Windows sends traffic to a port nobody serves.
/// V2pn watches the process: a core that exits on its own is restarted with growing pauses, and when that
/// does not help V2pn switches off, which clears its own system proxy, and says why.
/// </summary>
public static class V2pnCoreWatch
{
    public static readonly EventChannel<EV2pnCoreState> StateChanged = new();

    /// <summary>The core exited without CoreStop asking for it. Carries the exit code.</summary>
    public static readonly EventChannel<int> CoreExited = new();

    private static readonly Lock Gate = new();
    private static readonly V2pnRestartPolicy Restarts = new();
    private static volatile EV2pnCoreState _state;
    private sealed record FailureInfo(EV2pnFailure Failure = EV2pnFailure.None, string? Detail = null,
        V2pnCoreError? Error = null, EV2pnFailureCause Cause = EV2pnFailureCause.Unknown);
    private static volatile FailureInfo _failure = new();

    /// <summary>The exit code of the last core that stopped on its own; for the diagnostics report.</summary>
    public static int? LastExitCode
    {
        get { lock (Gate) { return field; } }
        set { lock (Gate) { field = value; } }
    }

    public static EV2pnCoreState State => _state;

    /// <summary>Kept after V2pn switches off, until the next connection attempt.</summary>
    public static EV2pnFailure Failure => _failure.Failure;

    /// <summary>The core's own words about the failure, already in the app language, when it gave any.</summary>
    public static string? FailureDetail => _failure.Detail;

    /// <summary>What the core itself said when it would not start, when V2pn could read it (<see cref="V2pnCoreError"/>).</summary>
    public static V2pnCoreError? CoreError => _failure.Error;

    /// <summary>Set only when V2pn saw the cause; otherwise Unknown, and the screen does not guess.</summary>
    public static EV2pnFailureCause FailureCause => _failure.Cause;

    // Keep PortBusy for the kill switch: an occupied port must never be treated as a fail-closed proxy.
    public static bool OwnPortBusy { get; internal set; }

    private static string? _lastProblem;
    private static V2pnCoreError? _startError;
    private static EV2pnFailureCause _lastCause;

    internal static EV2pnFailureCause ObservedCause
    {
        get { lock (Gate) { return _lastCause; } }
    }

    /// <summary>The last message of a failed start, so the failure can be explained later.</summary>
    public static void NoteProblem(string? message, EV2pnFailureCause cause = EV2pnFailureCause.Unknown)
    {
        if (message.IsNotEmpty())
        {
            lock (Gate)
            {
                _lastProblem = message;
                if (cause != EV2pnFailureCause.Unknown)
                {
                    _lastCause = cause;
                }
            }
        }
    }

    /// <summary>A core that exited while it was being started said why: that outranks the "failed to run" around it.</summary>
    public static void NoteCoreError(V2pnCoreError? error)
    {
        if (error != null)
        {
            lock (Gate)
            {
                _startError = error;
            }
        }
    }

    public static void MarkStarting()
    {
        lock (Gate)
        {
            _startError = null;
            _lastProblem = null;
            _lastCause = EV2pnFailureCause.Unknown;
            OwnPortBusy = false;
            _failure = new();
            // A restart after a crash keeps saying "reconnecting" until the core is up.
            if (State != EV2pnCoreState.Restarting)
            {
                Restarts.Reset();
                Set(EV2pnCoreState.Starting);
            }
        }
    }

    public static void MarkRunning()
    {
        lock (Gate)
        {
            Restarts.Started(DateTime.UtcNow);
            Set(EV2pnCoreState.Running);
        }
    }

    // The core and its helper can exit together. Only the first exit of a running core consumes a retry.
    internal static bool TryBeginRestart(out TimeSpan? delay)
    {
        lock (Gate)
        {
            if (State != EV2pnCoreState.Running)
            {
                delay = null;
                return false;
            }
            delay = Restarts.NextDelay(DateTime.UtcNow);
            Set(EV2pnCoreState.Restarting);
            return true;
        }
    }

    /// <summary>A new attempt that never reached the core (VPN rights refused) replaces the old failure.</summary>
    public static void ClearFailure()
    {
        lock (Gate)
        {
            _failure = new();
            if (State == EV2pnCoreState.Failed)
            {
                Set(EV2pnCoreState.Stopped);
            }
        }
    }

    /// <summary>Off, by the user or after a failure; the failure stays readable.</summary>
    public static void MarkStopped()
    {
        lock (Gate)
        {
            Set(EV2pnCoreState.Stopped);
        }
    }

    /// <param name="error">What the core wrote before it stopped. A cause V2pn saw itself before the start comes first.</param>
    public static void MarkFailed(EV2pnFailure failure, string? detail = null, V2pnCoreError? error = null)
    {
        lock (Gate)
        {
            var coreError = _startError ?? (failure == EV2pnFailure.KeepsStopping || _lastProblem == null ? error : null);
            _failure = new(failure, coreError?.Line ?? (detail.IsNotEmpty() ? detail : _lastProblem), coreError, _lastCause);
            Set(EV2pnCoreState.Failed);
        }
    }

    private static void Set(EV2pnCoreState state)
    {
        _state = state;
        StateChanged.Publish(state);
    }
}

/// <summary>
/// How long to wait before restarting a core that died, and when to stop trying. A core that ran for a
/// minute counts as healthy again, so one crash a day never adds up to "keeps stopping".
/// </summary>
public sealed class V2pnRestartPolicy
{
    private static readonly int[] _delaysSeconds = [1, 2, 5, 15, 30];
    private static readonly TimeSpan _stableAfter = TimeSpan.FromSeconds(60);

    private int _attempts;
    private DateTime? _startedUtc;

    public int MaxAttempts => _delaysSeconds.Length;

    /// <summary>The core is up.</summary>
    public void Started(DateTime nowUtc) => _startedUtc = nowUtc;

    public void Reset()
    {
        _attempts = 0;
        _startedUtc = null;
    }

    /// <summary>The pause before the next restart, or null when it is time to give up.</summary>
    public TimeSpan? NextDelay(DateTime nowUtc)
    {
        if (_startedUtc is { } started && nowUtc - started >= _stableAfter)
        {
            _attempts = 0;
        }
        _startedUtc = null;
        if (_attempts >= _delaysSeconds.Length)
        {
            return null;
        }
        return TimeSpan.FromSeconds(_delaysSeconds[_attempts++]);
    }
}

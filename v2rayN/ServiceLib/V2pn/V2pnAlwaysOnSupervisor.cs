namespace ServiceLib;

/// <summary>What <see cref="V2pnAlwaysOnSupervisor"/> needs from the running V2pn; the tests give it a pretend one.</summary>
public interface IV2pnAlwaysOnHost
{
    /// <summary>The mode's settings and what it remembers. <see cref="SaveAsync"/> writes them.</summary>
    V2pnAlwaysOnItem Item { get; }

    /// <summary>The person is connected (or was, when the connection fell): there is something to keep.</summary>
    bool Wanted { get; }

    /// <summary>
    /// Somebody else is deciding about the connection now: a command waiting for its confirmation, a search the person
    /// started, a bypass way on trial. The supervisor stands aside.
    /// </summary>
    bool Busy { get; }

    /// <summary>The person asked for no interruptions: V2pn does not leave a connection that works.</summary>
    bool Protected { get; }

    string? ServerId { get; }

    /// <summary>Changes with every restart of the core and every request to connect: whoever made it, what was known is old.</summary>
    long Revision { get; }

    /// <summary>The cores of the connection run.</summary>
    bool CoreUp { get; }

    /// <summary>The cores are being started or restarted this very moment.</summary>
    bool CoreStarting { get; }

    /// <summary>
    /// The core did not start for a reason another server would not cure: something holds the local port, or the route names
    /// a list of sites that is not there.
    /// </summary>
    bool LocalFault { get; }

    /// <summary>
    /// The missing list is named by the server in use itself (a whole config, its provider's rules), not by the person's
    /// route: if it cannot be downloaded, another server is the cure after all.
    /// </summary>
    Task<bool> FaultIsServersAsync();

    /// <summary>
    /// VPN mode: everything goes through the tunnel, V2pn's own questions for the addresses of other servers too. The core
    /// lets those past the server in use only for the names it was started with (<see cref="V2pnAlwaysOn.NamesAsync"/>).
    /// </summary>
    bool Tunnel { get; }

    /// <summary>One small request through the server, shown nowhere.</summary>
    Task<bool> BeatAsync(CancellationToken ct);

    /// <summary>The full check the window shows, with its second site. False only when the server carries nothing.</summary>
    Task<bool> CheckAsync(CancellationToken ct);

    /// <summary>Whether the computer reaches the internet past the VPN; null when that cannot be asked (VPN mode).</summary>
    Task<bool?> InternetAsync(CancellationToken ct);

    Task<ProfileItem?> FindAsync(string id);

    string? CountryOf(ProfileItem server);

    /// <summary>The servers to ask, in waves (<see cref="V2pnAlwaysOnPlan.Waves"/>).</summary>
    Task<List<List<V2pnStandIn>>> WavesAsync(V2pnHome home, string? currentId, Func<string, bool> resting);

    /// <summary>Asks the servers directly, each through a test core of its own, and tells each answer at once.</summary>
    Task ProbeAsync(IReadOnlyList<ProfileItem> servers, Action<string, int> answered, CancellationToken ct);

    /// <summary>The server failed most of its last checks.</summary>
    bool Flaky(string id);

    /// <summary>Selects the server and connects through it. True once the connection was checked and works.</summary>
    Task<bool> SwitchAsync(string id, CancellationToken ct);

    /// <summary>Starts the cores again with the same server. True once the connection was checked and works.</summary>
    Task<bool> RestartAsync(CancellationToken ct);

    /// <summary>Cures a <see cref="LocalFault"/> where V2pn can: downloads the missing lists. True when it did.</summary>
    Task<bool> RepairAsync(CancellationToken ct);

    /// <summary>Updates the subscriptions past the VPN. True when they brought something new.</summary>
    Task<bool> RefreshSubscriptionsAsync(CancellationToken ct);

    /// <summary>Tries the ways around a block on the server in use, when the person has them on. True when one works.</summary>
    Task<bool> TryBypassAsync(CancellationToken ct);

    /// <summary>
    /// Programs and sites with a server of their own, as the running core has them; empty when it cannot be asked about
    /// them (it was started without the mode, or with a whole configuration of the person's own).
    /// </summary>
    Task<List<V2pnOwnRoute>> RoutesAsync();

    /// <summary>
    /// There are such routes, but the running core was started before the mode was turned on and cannot be asked about them:
    /// the next start of the core cures that.
    /// </summary>
    Task<bool> RoutesUnknownAsync();

    /// <summary>
    /// The cores of the connection can take this server for a single program: a candidate is tested on a core of its own kind,
    /// and one that the running cores do not know would leave the program without its route.
    /// </summary>
    bool CanCarry(ProfileItem server);

    /// <summary>One small request the way the route goes; the next one goes to another site if this gets no answer.</summary>
    Task<bool> RouteBeatAsync(V2pnOwnRoute route, CancellationToken ct);

    /// <summary>Remembers the server that stands in for the route's own one (null: none). It counts from the next start of the core.</summary>
    Task StandInAsync(V2pnOwnRoute route, string? serverId);

    void RouteMoved(V2pnRouteMove move);

    /// <summary>Puts the system proxy back on V2pn when another program took it away.</summary>
    Task HoldProxyAsync();

    /// <summary>
    /// No core has run for a while: programs go directly meanwhile instead of nowhere. Does nothing with the kill switch on.
    /// </summary>
    Task ReleaseProxyAsync();

    Task SaveAsync();

    void Say(V2pnAlwaysOnStatus status);

    void Moved(V2pnAlwaysOnMove move);

    void Log(string message);

    DateTimeOffset Now { get; }

    Task DelayAsync(TimeSpan time, CancellationToken ct);
}

/// <summary>
/// V2pn: keeps the connection of the always-connected mode (<see cref="V2pnAlwaysOn"/>). One loop, one decision at a time:
/// look at the connection; if it is gone, find out whose fault it is (the computer's own network, the core, the server)
/// and cure that. It has no last attempt. Whatever fails here is tried again after a pause that never grows past a minute.
/// </summary>
public sealed partial class V2pnAlwaysOnSupervisor(IV2pnAlwaysOnHost host)
{
    /// <summary>How often a connection that works is asked; five minutes, as without the mode, would be five minutes of nothing.</summary>
    public static readonly TimeSpan Beat = TimeSpan.FromSeconds(20);

    /// <summary>The same right after a change of server, while it is not known how good the new one is.</summary>
    public static readonly TimeSpan BeatFresh = TimeSpan.FromSeconds(8);

    private static readonly TimeSpan FreshFor = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(5);

    // Nothing to keep; connecting or turning the mode on wakes the loop at once.
    private static readonly TimeSpan OffPause = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(1);

    /// <summary>A core that is being started gets this long before the search begins without it.</summary>
    public static readonly TimeSpan StartGrace = TimeSpan.FromSeconds(25);

    /// <summary>How long the first answer waits for one from the person's own country, and that one for a quicker one.</summary>
    public static readonly TimeSpan WaitForNear = TimeSpan.FromSeconds(3);

    /// <summary>
    /// The same in VPN mode, where Windows takes seconds to find a server's address: it asks the network card's name server
    /// first, which the tunnel does not let it reach. A server whose address is known already would always win.
    /// </summary>
    public static readonly TimeSpan WaitForNearInTunnel = TimeSpan.FromSeconds(8);

    private static readonly TimeSpan WaitForQuicker = TimeSpan.FromMilliseconds(800);
    private static readonly TimeSpan WaveLimit = TimeSpan.FromSeconds(45);

    /// <summary>When nothing answers, all the servers are asked again only this often; between that the first wave is.</summary>
    public static readonly TimeSpan AllAgain = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan SubsAgain = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan BypassAgain = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan RepairAgain = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Standing aside ends after this: a question left open on the screen of an empty room must not hold the mode for days.
    /// </summary>
    public static readonly TimeSpan AsideLimit = TimeSpan.FromMinutes(5);

    /// <summary>With no core at all for this long, programs are let out directly (unless the kill switch is on).</summary>
    public static readonly TimeSpan ReleaseAfter = TimeSpan.FromMinutes(2);

    /// <summary>A server that fell this often within <see cref="FallsWithin"/> is left even though it answers in between.</summary>
    public const int FallsToLeave = 4;

    public static readonly TimeSpan FallsWithin = TimeSpan.FromMinutes(10);

    private static readonly TimeSpan[] Pauses =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(20), TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(1)];

    /// <summary>The first look at the person's country after leaving it; later ones are up to <see cref="HomeLookMax"/> apart.</summary>
    public static readonly TimeSpan HomeLook = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan HomeLookMax = TimeSpan.FromHours(1);
    private static readonly TimeSpan HomeConfirm = TimeSpan.FromMinutes(3);

    private readonly Dictionary<string, (int Strikes, DateTimeOffset Until)> _resting = [];
    private readonly Queue<DateTimeOffset> _falls = new();
    private readonly SemaphoreSlim _nudge = new(0, 1);

    private DateTimeOffset? _outage;
    private DateTimeOffset? _lastGood;
    private DateTimeOffset? _coreDown;
    private DateTimeOffset? _allAsked;
    private DateTimeOffset? _subsAsked;
    private DateTimeOffset? _bypassTried;
    private DateTimeOffset? _repairTried;
    private DateTimeOffset? _aside;
    private (string Text, DateTimeOffset At)? _error;
    private DateTimeOffset _movedAt = DateTimeOffset.MinValue;
    private DateTimeOffset _homeLookAt = DateTimeOffset.MaxValue;
    private int _homeMisses;
    private int _homeHits;
    private int _round;
    private bool _fallCounted;
    private bool _restartTried;
    private bool _released;
    private bool _tunnelRenewed;

    /// <summary>Something happened (the network came back, a core gave up): look now, not when the pause ends.</summary>
    public void Nudge()
    {
        try
        {
            _nudge.Release();
        }
        catch (SemaphoreFullException)
        {
            // One is waiting already.
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TimeSpan pause;
            try
            {
                pause = await StepAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // The loop is the mode: an error in one step must not end it.
                // The same one every few seconds for days would bury the log.
                if (_error is not { } last || last.Text != ex.Message || host.Now - last.At > TimeSpan.FromMinutes(30))
                {
                    _error = (ex.Message, host.Now);
                    host.Log($"V2pn always on: a step failed, going on: {ex}");
                }
                pause = Idle;
            }
            try
            {
                using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
                await Task.WhenAny(host.DelayAsync(pause, wait.Token), _nudge.WaitAsync(wait.Token));
                wait.Cancel();
            }
            catch (OperationCanceledException)
            {
            }
        }
    }

    /// <summary>One look at the connection and whatever it takes. Returns the pause before the next one.</summary>
    internal async Task<TimeSpan> StepAsync(CancellationToken ct)
    {
        if (!host.Item.Enabled || !host.Wanted)
        {
            Forget();
            host.Say(new(EV2pnAlwaysOnPhase.Off));
            return OffPause;
        }
        await FollowPersonAsync();
        if (Aside())
        {
            return Idle;
        }

        var seen = Seen();
        if (host.CoreUp)
        {
            _coreDown = null;
            _released = false;
            // Two looks of different kinds before anything is touched: a light request, then the window's check with two sites.
            if (await host.BeatAsync(ct) || await host.CheckAsync(ct))
            {
                return seen == Seen() ? await AliveAsync(ct) : Soon;
            }
        }
        else
        {
            _coreDown ??= host.Now;
            if (host.CoreStarting && host.Now - _coreDown < StartGrace)
            {
                return Soon;
            }
        }
        return seen == Seen() && !Aside() ? await RecoverAsync(ct) : Soon;
    }

    private bool Aside()
    {
        if (!host.Busy)
        {
            _aside = null;
            return false;
        }
        _aside ??= host.Now;
        return host.Now - _aside < AsideLimit;
    }

    private (string?, long, bool) Seen() => (host.ServerId, host.Revision, host.Wanted);

    #region The connection works

    private async Task<TimeSpan> AliveAsync(CancellationToken ct)
    {
        if (_outage is { } since)
        {
            _outage = null;
            var down = host.Now - since;
            host.Item.DownSeconds += (long)Math.Round(down.TotalSeconds);
            host.Item.LastDown = since.ToUnixTimeSeconds();
            await host.SaveAsync();
            host.Log($"V2pn always on: the connection is back after {down.TotalSeconds:0} s");
        }
        _lastGood = host.Now;
        _round = 0;
        _fallCounted = _restartTried = _tunnelRenewed = false;
        _allAsked = null;
        host.Say(new(EV2pnAlwaysOnPhase.Watching));
        await host.HoldProxyAsync();
        if (await LookRoutesAsync(ct))
        {
            return Soon;
        }
        await LookHomeAsync(ct);
        return host.Now - _movedAt < FreshFor ? BeatFresh : Beat;
    }

    #endregion The connection works

    #region The connection is gone

    private async Task<TimeSpan> RecoverAsync(CancellationToken ct)
    {
        if (_outage == null)
        {
            // Counted from the last look that was good, not from the one that noticed: the person was without a connection in
            // between. Not over a longer hole than looks leave (the computer slept, V2pn has just started).
            _outage = _lastGood is { } good && host.Now - good < TimeSpan.FromMinutes(2) ? good : host.Now;
            host.Log($"V2pn always on: the connection is gone (the core {(host.CoreUp ? "runs" : "does not run")})");
        }

        // The computer's own internet first: with the router off every server looks dead, and hopping between them would
        // leave the person far from home for nothing.
        if (await host.InternetAsync(ct) == false)
        {
            host.Say(new(EV2pnAlwaysOnPhase.NoInternet));
            _round = 0;
            return Idle;
        }

        if (!_fallCounted)
        {
            _fallCounted = true;
            _falls.Enqueue(host.Now);
        }
        while (_falls.TryPeek(out var fall) && host.Now - fall > FallsWithin)
        {
            _falls.Dequeue();
        }
        await ReleaseWhenLongAsync();

        if (host.LocalFault && !host.CoreUp)
        {
            // The port is held (a core of V2pn's own that does not go down, or another program), or the core turns every
            // configuration down for a list that is gone: no server cures that.
            host.Say(new(EV2pnAlwaysOnPhase.Waiting));
            if (_repairTried is not { } repair || host.Now - repair >= RepairAgain)
            {
                _repairTried = host.Now;
                if (await host.RepairAsync(ct))
                {
                    host.Log("V2pn always on: the missing lists are downloaded");
                }
            }
            var before = Seen();
            if (await host.RestartAsync(ct))
            {
                return await AliveAsync(ct);
            }
            if (before.Item1 != host.ServerId || !host.LocalFault)
            {
                return Soon;
            }
            if (!await host.FaultIsServersAsync())
            {
                return Pause();
            }
        }

        var shaky = _falls.Count >= FallsToLeave;
        var home = new V2pnHome(host.Item.HomeId, host.Item.HomeCountry, host.Item.HomeSubId);
        var waves = await host.WavesAsync(home, host.ServerId, Resting);
        var all = _allAsked is not { } asked || host.Now - asked >= AllAgain;
        if (!all)
        {
            waves = waves.Take(1).ToList();
        }
        var total = waves.Sum(w => w.Count);
        var tried = 0;
        V2pnStandIn? own = null;
        var ownMs = 0;
        foreach (var wave in waves)
        {
            host.Say(new(EV2pnAlwaysOnPhase.Searching, Tried: tried, Total: total));
            var seen = Seen();
            var answers = await RaceAsync(wave, host.ServerId, ct);
            tried += wave.Count;
            if (seen != Seen() || Aside())
            {
                return Soon;
            }
            if (answers.GetValueOrDefault(host.ServerId ?? string.Empty) is > 0 and var ms)
            {
                (own, ownMs) = (wave.First(s => s.Server.IndexId == host.ServerId), ms);
            }
            var ranked = V2pnAlwaysOnPlan.Rank(wave, answers, host.ServerId, !_restartTried && !shaky, Resting, host.Flaky);
            foreach (var pick in ranked.Take(4))
            {
                // It may have come back while the others were asked; leaving a server that works is worse than the wait.
                if (!shaky && host.CoreUp && await host.BeatAsync(ct))
                {
                    host.Log("V2pn always on: the server answers again; staying on it");
                    return await AliveAsync(ct);
                }
                if (seen != Seen() || Aside())
                {
                    return Soon;
                }
                if (await ConnectAsync(pick, answers[pick.Server.IndexId], home: false, ct))
                {
                    return await AliveAsync(ct);
                }
                if (!host.Wanted || host.LocalFault)
                {
                    return Soon;
                }
                seen = Seen();
            }
        }
        if (all)
        {
            _allAsked = host.Now;
        }

        // Nothing better: the server in use, even one that keeps falling. And a core that is not running is started in any
        // case: with it up, what the rules send directly works while the search goes on.
        if ((own != null && own.Server.IndexId == host.ServerId && await ConnectAsync(own, ownMs, home: false, ct))
            || (!host.CoreUp && !host.CoreStarting && await host.RestartAsync(ct)))
        {
            return await AliveAsync(ct);
        }
        _restartTried = false;
        if (!host.Wanted)
        {
            return Soon;
        }
        host.Say(new(EV2pnAlwaysOnPhase.Waiting, Tried: tried, Total: total));
        if (_round == 0)
        {
            host.Log($"V2pn always on: none of {total} servers answered; going on");
        }

        if (host.Tunnel && host.CoreUp && !_tunnelRenewed)
        {
            // The core in the tunnel may have been started before the mode was turned on, or before the list of servers
            // changed: then the question for a server's address went to the dead server, and nobody could answer.
            _tunnelRenewed = true;
            _allAsked = null;
            host.Log("V2pn always on: starting the tunnel again, so that the servers' addresses are found past it");
            return await host.RestartAsync(ct) ? await AliveAsync(ct) : Soon;
        }

        // The servers may have moved: providers change addresses exactly when the old ones are blocked.
        if (_subsAsked is not { } subs || host.Now - subs >= SubsAgain)
        {
            _subsAsked = host.Now;
            if (await host.RefreshSubscriptionsAsync(ct))
            {
                host.Log("V2pn always on: the subscriptions brought other servers");
                _allAsked = null;
                _tunnelRenewed = false;
                return Soon;
            }
        }
        if (host.CoreUp && (_bypassTried is not { } bypass || host.Now - bypass >= BypassAgain))
        {
            _bypassTried = host.Now;
            if (await host.TryBypassAsync(ct))
            {
                return Soon;
            }
        }
        return Pause();
    }

    private TimeSpan Pause() => Pauses[Math.Min(_round++, Pauses.Length - 1)];

    private async Task ReleaseWhenLongAsync()
    {
        if (!_released && _coreDown is { } since && host.Now - since >= ReleaseAfter)
        {
            _released = true;
            await host.ReleaseProxyAsync();
        }
    }

    /// <summary>
    /// Asks a wave and stops as soon as the choice is good enough: an answer from the person's country (or from the server
    /// in use) waits a moment for a quicker one, an answer from elsewhere waits a little for one from the person's country.
    /// Servers that keep silent take their whole timeout, and nobody waits for them.
    /// </summary>
    /// <param name="currentId">The server in use, whose own answer ends the wait.</param>
    private async Task<IReadOnlyDictionary<string, int>> RaceAsync(List<V2pnStandIn> wave, string? currentId, CancellationToken ct)
    {
        var answers = new ConcurrentDictionary<string, int>();
        var near = wave.Where(s => s.Near || s.Server.IndexId == currentId).Select(s => s.Server.IndexId).ToHashSet();
        var any = new TaskCompletionSource();
        var good = new TaskCompletionSource();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var run = host.ProbeAsync(wave.Select(s => s.Server).ToList(), (id, ms) =>
        {
            if (ms <= 0)
            {
                return;
            }
            answers[id] = ms;
            any.TrySetResult();
            if (near.Contains(id) && !Resting(id))
            {
                good.TrySetResult();
            }
        }, stop.Token);
        try
        {
            await Task.WhenAny(run, any.Task, host.DelayAsync(WaveLimit, stop.Token));
            if (!run.IsCompleted && any.Task.IsCompleted)
            {
                await Task.WhenAny(run, good.Task, host.DelayAsync(host.Tunnel ? WaitForNearInTunnel : WaitForNear, stop.Token));
            }
            if (!run.IsCompleted && any.Task.IsCompleted)
            {
                await Task.WhenAny(run, host.DelayAsync(WaitForQuicker, stop.Token));
            }
        }
        finally
        {
            stop.Cancel();
            try
            {
                await run;
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                host.Log($"V2pn always on: the servers could not be asked: {ex.Message}");
            }
        }
        ct.ThrowIfCancellationRequested();
        return new Dictionary<string, int>(answers);
    }

    /// <summary>Connects through the chosen server (or starts the core again when it is the one in use) and settles the books.</summary>
    private async Task<bool> ConnectAsync(V2pnStandIn pick, int ms, bool home, CancellationToken ct)
    {
        var id = pick.Server.IndexId;
        if (id == host.ServerId)
        {
            _restartTried = true;
            host.Log("V2pn always on: the server answers a fresh core; starting the core again");
            return await host.RestartAsync(ct);
        }

        var fromId = host.ServerId;
        var from = fromId.IsNullOrEmpty() ? null : await host.FindAsync(fromId);
        host.Say(new(EV2pnAlwaysOnPhase.Switching, pick.Server));
        host.Log($"V2pn always on: connecting to {pick.Server.IndexId} ({pick.Place}, {pick.Country ?? "country unknown"}, {ms} ms)");
        // Noted before the change: a server that is neither the person's nor this one was chosen by somebody else.
        var standInBefore = host.Item.StandInId;
        host.Item.StandInId = id == host.Item.HomeId ? null : id;
        var works = await host.SwitchAsync(id, ct);
        if (host.ServerId != id)
        {
            // The core refused its settings and V2pn went back, or the person chose another one meanwhile.
            host.Item.StandInId = host.ServerId == fromId ? standInBefore : host.Item.StandInId;
            Rest(id);
            return false;
        }
        if (!works)
        {
            Rest(id);
            return false;
        }

        if (!home && fromId.IsNotEmpty())
        {
            Rest(fromId!);
        }
        _falls.Clear();
        _movedAt = host.Now;
        _homeHits = 0;
        _homeMisses = 0;
        _homeLookAt = host.Now + HomeLook;
        host.Item.Switches++;
        await host.SaveAsync();
        host.Moved(new(from, pick.Server, home, _outage is { } since ? host.Now - since : TimeSpan.Zero));
        return true;
    }

    #endregion The connection is gone

    #region Servers that failed

    private static readonly TimeSpan[] Rests = [TimeSpan.FromMinutes(10), TimeSpan.FromMinutes(30), TimeSpan.FromHours(2)];

    private void Rest(string id)
    {
        var strikes = Math.Min(_resting.TryGetValue(id, out var was) && host.Now - was.Until < TimeSpan.FromHours(3) ? was.Strikes + 1 : 1, Rests.Length);
        _resting[id] = (strikes, host.Now + Rests[strikes - 1]);
    }

    private bool Resting(string id) => _resting.TryGetValue(id, out var rest) && host.Now < rest.Until;

    #endregion Servers that failed

    #region The person's own choice

    /// <summary>
    /// A server that V2pn did not choose was chosen by the person: from now on it is the one to come back to. An update of
    /// a subscription may put a new record in the place of the old one; that is not a choice.
    /// </summary>
    private async Task FollowPersonAsync()
    {
        var item = host.Item;
        var id = host.ServerId;
        if (id == item.HomeId)
        {
            // The person went back by themselves, or V2pn did.
            item.StandInId = null;
        }
        if (id.IsNullOrEmpty() || id == item.HomeId || id == item.StandInId)
        {
            return;
        }
        if (await host.FindAsync(id!) is not { } server)
        {
            return;
        }
        var before = item.StandInId.IsNotEmpty() ? item.StandInId : item.HomeId;
        if (before.IsNotEmpty() && await host.FindAsync(before!) == null)
        {
            // V2pn itself took the first server it found, whatever its country: home stays where it was.
            item.StandInId = id;
            await host.SaveAsync();
            return;
        }
        item.HomeId = id;
        item.HomeCountry = host.CountryOf(server);
        item.HomeSubId = server.Subid;
        item.StandInId = null;
        _resting.Remove(id!);
        _falls.Clear();
        _homeLookAt = DateTimeOffset.MaxValue;
        await host.SaveAsync();
    }

    /// <summary>
    /// After a move to another country the person's own is looked at now and then, and V2pn goes back once it has answered
    /// twice, some minutes apart. A move within the country is left as it is: going back would only cost a break.
    /// </summary>
    private async Task LookHomeAsync(CancellationToken ct)
    {
        var item = host.Item;
        if (!item.ReturnHome || item.StandInId.IsNullOrEmpty() || host.ServerId != item.StandInId || host.Protected)
        {
            return;
        }
        if (_homeLookAt == DateTimeOffset.MaxValue)
        {
            // V2pn was started again while away.
            _homeLookAt = host.Now + HomeLook;
            return;
        }
        if (host.Now < _homeLookAt)
        {
            return;
        }
        var home = new V2pnHome(item.HomeId, item.HomeCountry, item.HomeSubId);
        var current = await host.FindAsync(host.ServerId!);
        if (current == null || (home.Country.IsNotEmpty()
            && string.Equals(host.CountryOf(current), home.Country, StringComparison.OrdinalIgnoreCase)))
        {
            _homeLookAt = host.Now + HomeLookMax;
            return;
        }
        // From a server of last resort (blocked sites stay blocked through it) any ordinary one is a way back.
        var last = V2pnAlwaysOnPlan.PlaceOf(current, host.CountryOf(current), home) == EV2pnStandIn.LastResort;
        var way = (await host.WavesAsync(home, null, _ => false)).SelectMany(w => w)
            .Where(s => s.Near || (last && s.Place != EV2pnStandIn.LastResort)).ToList();
        // A server that let the person down a while ago rests here too, longer each time: one that answers tests and falls
        // soon after would otherwise be taken back every quarter of an hour, for days.
        var near = way.Where(s => !Resting(s.Server.IndexId)).Take(last ? V2pnAlwaysOnPlan.WaveSize : 8).ToList();
        if (near.Count == 0)
        {
            _homeLookAt = host.Now + (way.Count == 0 ? HomeLookMax : HomeLook);
            return;
        }
        var seen = Seen();
        var answers = await RaceAsync(near, host.ServerId, ct);
        if (seen != Seen() || Aside())
        {
            return;
        }
        // The person's own server first, then the quickest of its country.
        var best = V2pnAlwaysOnPlan.Rank(near, answers, null, false, _ => false, host.Flaky).FirstOrDefault();
        if (best == null)
        {
            _homeHits = 0;
            _homeLookAt = host.Now + TimeSpan.FromTicks(Math.Min(HomeLook.Ticks << Math.Min(++_homeMisses, 4), HomeLookMax.Ticks));
            return;
        }
        if (++_homeHits < 2)
        {
            _homeLookAt = host.Now + HomeConfirm;
            return;
        }

        var away = host.ServerId!;
        host.Log("V2pn always on: the person's country answers again; going back");
        if (await ConnectAsync(best, answers[best.Server.IndexId], home: true, ct))
        {
            host.Say(new(EV2pnAlwaysOnPhase.Watching));
            return;
        }
        // It answered a test and not a connection: back at once to the server that worked, and no hurry next time.
        _homeHits = 0;
        _homeLookAt = host.Now + HomeLookMax;
        if (host.Wanted && !Aside() && await host.FindAsync(away) is { } worked)
        {
            _outage ??= host.Now;
            item.StandInId = away;
            if (await host.SwitchAsync(away, ct))
            {
                host.Say(new(EV2pnAlwaysOnPhase.Watching));
            }
            else
            {
                host.Log($"V2pn always on: {worked.IndexId} does not take the connection back; searching");
            }
        }
        Nudge();
    }

    #endregion The person's own choice

    private void Forget()
    {
        _outage = _lastGood = _coreDown = _allAsked = null;
        _round = 0;
        _fallCounted = _restartTried = _released = _tunnelRenewed = false;
        _falls.Clear();
        _routes.Clear();
    }
}

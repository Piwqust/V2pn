namespace ServiceLib;

/// <summary>
/// V2pn: programs and sites with a server of their own (<see cref="V2pnOwnRoutes"/>). They are looked at only while the
/// selected server works: when it does not, nothing can be said about theirs, and it goes first. A stand-in takes a start of
/// the core, a break of about a second for everything, so it is taken only for a server that stays silent, and one that comes
/// and goes is left instead of being waited for again and again.
/// </summary>
public sealed partial class V2pnAlwaysOnSupervisor
{
    /// <summary>How often each of them is asked for.</summary>
    public static readonly TimeSpan RouteBeat = TimeSpan.FromSeconds(30);

    // A group in a core that has just started has not measured its servers yet and would look dead.
    private static readonly TimeSpan RouteSettle = TimeSpan.FromSeconds(12);

    // Each try that finds a server costs a break for everything else, so they do not follow each other closely.
    private static readonly TimeSpan[] RoutePauses = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5)];

    /// <summary>How many servers are tried in a row for one route.</summary>
    private const int RouteTries = 3;

    // Its own server answers a fresh core, so the running one is at fault: true once, not every minute.
    private static readonly TimeSpan RouteCoreAgain = TimeSpan.FromMinutes(30);

    private sealed class RouteCare
    {
        public DateTimeOffset LookAt = DateTimeOffset.MinValue;
        public DateTimeOffset HomeLookAt = DateTimeOffset.MaxValue;
        public int Round;
        public int HomeHits;
        public int HomeMisses;
        public int HomeFails;
        public DateTimeOffset CoreTried = DateTimeOffset.MinValue;
        public readonly Queue<DateTimeOffset> Falls = new();
    }

    private readonly Dictionary<string, RouteCare> _routes = [];
    private long _routesRevision = -1;
    private DateTimeOffset _routesFrom;
    private bool _routesAsked;

    /// <summary>True when the core was started again for one of them: whatever else was to be looked at waits for the next step.</summary>
    private async Task<bool> LookRoutesAsync(CancellationToken ct)
    {
        if (host.Protected)
        {
            return false;
        }
        if (_routesRevision != host.Revision)
        {
            _routesRevision = host.Revision;
            _routesFrom = host.Now + RouteSettle;
        }
        if (host.Now < _routesFrom)
        {
            return false;
        }
        if (await host.RoutesUnknownAsync())
        {
            if (_routesAsked)
            {
                return false;
            }
            _routesAsked = true;
            host.Log("V2pn always on: starting the core again, so that it can be asked about pinned programs and sites");
            await host.RestartAsync(ct);
            return true;
        }
        _routesAsked = false;
        var carries = new Dictionary<string, bool>();
        foreach (var route in await host.RoutesAsync())
        {
            // Without a server and without a country to look in, it follows the ordinary rules, and those work.
            if (route.ServerId == null && route.Home.Country.IsNullOrEmpty())
            {
                continue;
            }
            if (!_routes.TryGetValue(route.Key, out var care))
            {
                care = _routes[route.Key] = new();
            }
            if (host.Now < care.LookAt)
            {
                continue;
            }
            var id = route.ServerId ?? string.Empty;
            if (!carries.TryGetValue(id, out var good))
            {
                carries[id] = good = id.Length > 0 && (await host.RouteBeatAsync(route, ct) || await host.RouteBeatAsync(route, ct));
            }
            if (good)
            {
                care.LookAt = host.Now + RouteBeat;
                care.Round = 0;
                if (await LookRouteHomeAsync(route, care, ct))
                {
                    return true;
                }
                continue;
            }
            // Through the selected server the same sites answer: then it is not the network.
            if (!await host.BeatAsync(ct))
            {
                return true;
            }
            host.Log($"V2pn always on: {route.Name}: its own server {id} does not answer");
            care.Falls.Enqueue(host.Now);
            while (host.Now - care.Falls.Peek() > FallsWithin)
            {
                care.Falls.Dequeue();
            }
            var changed = await MoveRouteAsync(route, care, ct);
            var next = host.Now + (changed ? RouteBeat : RoutePauses[Math.Min(care.Round++, RoutePauses.Length - 1)]);
            // Unless a longer pause was called for.
            care.LookAt = care.LookAt > next ? care.LookAt : next;
            if (changed)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>Finds another server for the route. True when the core was started again, whatever came of it.</summary>
    private async Task<bool> MoveRouteAsync(V2pnOwnRoute route, RouteCare care, CancellationToken ct)
    {
        var tries = 0;
        var shaky = care.Falls.Count >= FallsToLeave;
        foreach (var all in (await host.WavesAsync(route.Home, route.ServerId, Resting)).Take(2))
        {
            // Pins are there for sites that do not work from Russia; the ordinary rules are the better way then.
            var wave = all.Where(s => host.CanCarry(s.Server) && (s.Place != EV2pnStandIn.LastResort || s.Server.IndexId == route.ServerId)).ToList();
            var seen = Seen();
            var answers = await RaceAsync(wave, route.ServerId, ct);
            if (seen != Seen() || Aside())
            {
                return tries > 0;
            }
            var mayRestart = !shaky && host.Now - care.CoreTried > RouteCoreAgain;
            foreach (var pick in V2pnAlwaysOnPlan.Rank(wave, answers, route.ServerId, mayRestart, Resting, host.Flaky))
            {
                // It may have come back meanwhile; nothing is torn for it then.
                if (tries == 0 && !shaky && route.ServerId != null && await host.RouteBeatAsync(route, ct))
                {
                    host.Log($"V2pn always on: {route.Name}: its server answers again; staying on it");
                    return false;
                }
                if (seen != Seen() || tries++ >= RouteTries)
                {
                    break;
                }
                var id = pick.Server.IndexId;
                var same = id == route.ServerId;
                if (same)
                {
                    care.CoreTried = host.Now;
                }
                else
                {
                    await host.StandInAsync(route, id == route.Home.Id ? null : id);
                }
                if (!await host.RestartAsync(ct))
                {
                    // Now the selected server does not answer: the next step sees to that, and then to this again.
                    return true;
                }
                seen = Seen();
                if (await RouteWorksAsync(route.Key, ct))
                {
                    if (!same)
                    {
                        await SettleRouteAsync(route, care, pick, home: false);
                    }
                    return true;
                }
                Rest(id);
            }
            if (tries >= RouteTries || seen != Seen())
            {
                break;
            }
        }
        if (tries > 0)
        {
            // None of them held: back to what was there, it may come back by itself.
            await host.StandInAsync(route, route.StandIn ? route.ServerId : null);
            await host.RestartAsync(ct);
            care.LookAt = host.Now + RoutePauses[^1];
        }
        else if (care.Round == 0)
        {
            host.Log($"V2pn always on: {route.Name}: no other server answers");
        }
        return tries > 0;
    }

    /// <summary>
    /// A stand-in in another country is left for the person's own once that has answered twice, some minutes apart, as with
    /// the selected server.
    /// </summary>
    private async Task<bool> LookRouteHomeAsync(V2pnOwnRoute route, RouteCare care, CancellationToken ct)
    {
        if (!route.StandIn || !host.Item.ReturnHome)
        {
            care.HomeLookAt = DateTimeOffset.MaxValue;
            return false;
        }
        if (care.HomeLookAt == DateTimeOffset.MaxValue)
        {
            care.HomeLookAt = host.Now + HomeLook;
            return false;
        }
        if (host.Now < care.HomeLookAt)
        {
            return false;
        }
        var current = await host.FindAsync(route.ServerId!);
        var near = (await host.WavesAsync(route.Home, null, _ => false)).SelectMany(w => w)
            .Where(s => s.Near && host.CanCarry(s.Server) && !Resting(s.Server.IndexId)).Take(8).ToList();
        if (near.Count == 0 || (current != null && route.Home.Country.IsNotEmpty()
            && string.Equals(host.CountryOf(current), route.Home.Country, StringComparison.OrdinalIgnoreCase)))
        {
            care.HomeLookAt = host.Now + HomeLookMax;
            return false;
        }
        var seen = Seen();
        var answers = await RaceAsync(near, route.ServerId, ct);
        if (seen != Seen() || Aside())
        {
            return false;
        }
        if (V2pnAlwaysOnPlan.Rank(near, answers, null, false, _ => false, host.Flaky).FirstOrDefault() is not { } best)
        {
            care.HomeHits = 0;
            care.HomeLookAt = host.Now + TimeSpan.FromTicks(Math.Min(HomeLook.Ticks << Math.Min(++care.HomeMisses, 4), HomeLookMax.Ticks));
            return false;
        }
        if (++care.HomeHits < 2)
        {
            care.HomeLookAt = host.Now + HomeConfirm;
            return false;
        }
        host.Log($"V2pn always on: {route.Name}: its own country answers again; going back");
        var id = best.Server.IndexId;
        await host.StandInAsync(route, id == route.Home.Id ? null : id);
        if (await host.RestartAsync(ct) && await RouteWorksAsync(route.Key, ct))
        {
            await SettleRouteAsync(route, care, best, home: true);
            return true;
        }
        // It answers tests and carries nothing: each such try costs everybody two breaks, so the next one is hours away.
        Rest(id);
        care.HomeHits = 0;
        care.HomeLookAt = host.Now + HomeLookMax * (2 << Math.Min(care.HomeFails++, 1));
        await host.StandInAsync(route, route.ServerId);
        await host.RestartAsync(ct);
        return true;
    }

    private async Task SettleRouteAsync(V2pnOwnRoute route, RouteCare care, V2pnStandIn pick, bool home)
    {
        if (!home && route.ServerId.IsNotEmpty())
        {
            Rest(route.ServerId!);
        }
        care.Falls.Clear();
        care.HomeLookAt = host.Now + HomeLook;
        care.HomeHits = care.HomeMisses = 0;
        if (home)
        {
            care.HomeFails = 0;
        }
        host.Log($"V2pn always on: {route.Name}: now through {pick.Server.IndexId} ({pick.Place}, {pick.Country ?? "country unknown"})");
        var from = route.ServerId.IsNullOrEmpty() ? null : await host.FindAsync(route.ServerId!);
        host.RouteMoved(new(route.Name, from, pick.Server, home));
    }

    /// <summary>Asks for the route through the core that has just started; a group in it needs a moment to choose.</summary>
    private async Task<bool> RouteWorksAsync(string key, CancellationToken ct)
    {
        for (var i = 0; i < 3; i++)
        {
            if ((await host.RoutesAsync()).FirstOrDefault(r => r.Key == key) is { ServerId.Length: > 0 } route && await host.RouteBeatAsync(route, ct))
            {
                return true;
            }
            await host.DelayAsync(TimeSpan.FromSeconds(2), ct);
        }
        return false;
    }
}

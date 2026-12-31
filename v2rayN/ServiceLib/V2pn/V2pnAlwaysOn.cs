namespace ServiceLib;

/// <summary>What the always-connected mode is doing now.</summary>
public enum EV2pnAlwaysOnPhase
{
    /// <summary>The mode is off, or V2pn is disconnected: there is nothing to keep.</summary>
    Off,

    /// <summary>The connection works and is watched.</summary>
    Watching,

    /// <summary>The computer itself has no internet: no server is to blame, V2pn waits for the network.</summary>
    NoInternet,

    /// <summary>The server stopped answering: others are being tried.</summary>
    Searching,

    /// <summary>One answered: V2pn connects to it.</summary>
    Switching,

    /// <summary>Nothing answered this time; the next try comes by itself.</summary>
    Waiting,
}

/// <param name="Server">The server being connected to (<see cref="EV2pnAlwaysOnPhase.Switching"/>).</param>
/// <param name="Tried">How many servers this search has asked, of <paramref name="Total"/>.</param>
public sealed record V2pnAlwaysOnStatus(EV2pnAlwaysOnPhase Phase, ProfileItem? Server = null, int Tried = 0, int Total = 0)
{
    /// <summary>There is no connection now and V2pn is bringing it back.</summary>
    public bool Recovering => Phase is EV2pnAlwaysOnPhase.NoInternet or EV2pnAlwaysOnPhase.Searching
        or EV2pnAlwaysOnPhase.Switching or EV2pnAlwaysOnPhase.Waiting;
}

/// <summary>V2pn moved to another server by itself.</summary>
/// <param name="Home">Back in the country the person chose, not away from a server that died.</param>
public sealed record V2pnAlwaysOnMove(ProfileItem? From, ProfileItem To, bool Home, TimeSpan Down);

/// <summary>
/// V2pn: "Всегда на связи", for a computer nobody sits at. V2pn's ordinary recovery is careful, because a person is there
/// to ask: it stays in the server's country and subscription, looks once in ten minutes and switches itself off when a core
/// will not start. Left alone for days it ends in exactly that: off, or on a dead server. With this mode on, the connection
/// the person asked for is kept by any means V2pn has, and it is never given up:
///
///  - the server is asked every few seconds, not every five minutes (<see cref="V2pnAlwaysOnSupervisor"/>);
///  - a dead one is replaced from the same country first, then from other subscriptions, then from other countries, and at
///    the end by whatever answers (<see cref="V2pnAlwaysOnPlan"/>);
///  - without internet in the computer itself no server is blamed, and none is changed;
///  - when nothing answers at all, the subscriptions are updated and the search goes on, for as long as it takes;
///  - the computer does not fall asleep (<see cref="V2pnKeepAwake"/>), and a V2pn that crashed is started again
///    (<see cref="V2pnRevive"/>).
///
/// Only the person ends it: Disconnect, or the mode's own switch.
/// </summary>
public static class V2pnAlwaysOn
{
    public static readonly EventChannel<V2pnAlwaysOnStatus> StatusChanged = new();

    public static readonly EventChannel<V2pnAlwaysOnMove> Moved = new();

    private static volatile V2pnAlwaysOnStatus _status = new(EV2pnAlwaysOnPhase.Off);

    public static V2pnAlwaysOnStatus Status => _status;

    public static V2pnAlwaysOnItem Item(Config config) => config.V2pnAlwaysOnItem ??= new();

    /// <summary>The mode is turned on.</summary>
    public static bool On(Config? config) => config?.V2pnAlwaysOnItem?.Enabled == true;

    /// <summary>The mode is on and there is a connection to keep: V2pn is connected, or on its way back.</summary>
    public static bool Keeping(Config? config) => On(config) && !V2pnConnection.IsOff(config!);

    /// <summary>
    /// The sites a connection is asked for. Over HTTPS only: for a plain HTTP address anybody on the way can answer "all is
    /// well", a provider whose plan has ended with its own page too, and V2pn would sit on such a server for days.
    /// </summary>
    internal static readonly string[] CheckUrls =
        ["https://www.gstatic.com/generate_204", "https://cp.cloudflare.com/generate_204", "https://www.apple.com/library/test/success.html"];

    /// <summary>
    /// What the window's check says about the server: true, it carries traffic; false, it does not; null, that cannot be
    /// told from it and <see cref="CheckUrls"/> have to be asked.
    /// </summary>
    /// <param name="url">The address the check asked first (the person's setting).</param>
    internal static bool? Proves(AvailabilityCheckResult check, string? url)
    {
        if (check.CanSearchForReplacement)
        {
            return false;
        }
        return check.IsAvailable && !check.CheckUrlFailed && Uri.TryCreate(url, UriKind.Absolute, out var asked) && asked.Scheme == Uri.UriSchemeHttps
            ? true
            : null;
    }

    /// <summary>
    /// The names V2pn itself has to look up while the server in use is dead: of the servers it may move to and of the
    /// subscriptions. In VPN mode such a question goes into the tunnel like everything else, and only the names the core was
    /// started with are asked past the server.
    /// </summary>
    public static async Task<List<string>> NamesAsync() =>
        Names(await ConfigDbQuery.ProfileItems(string.Empty) ?? [], await ConfigDbQuery.SubItems() ?? []);

    internal static List<string> Names(IEnumerable<ProfileItem> servers, IEnumerable<SubItem> subscriptions) =>
        servers.Where(s => s.ConfigType != EConfigType.Custom && V2pnAlwaysOnPlan.Usable(s, null, null)).Select(s => s.Address.Trim())
            .Concat(subscriptions.Where(s => s.Enabled)
                .SelectMany(s => $"{s.Url},{s.MoreUrl}".Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Select(url => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : string.Empty))
            .Where(Utils.IsDomain).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    internal static void Say(V2pnAlwaysOnStatus status)
    {
        if (_status == status)
        {
            return;
        }
        _status = status;
        StatusChanged.Publish(status);
    }

    /// <summary>
    /// Turns the mode on or off in the settings; the caller saves them. The server in use becomes the one to come back to,
    /// and the count of what happened starts anew.
    /// </summary>
    public static void Set(Config config, bool on, DateTimeOffset now)
    {
        var item = Item(config);
        if (item.Enabled == on)
        {
            return;
        }
        item.Enabled = on;
        item.HomeId = item.HomeCountry = item.HomeSubId = item.StandInId = null;
        item.Routes = null;
        if (on)
        {
            item.Since = now.ToUnixTimeSeconds();
            item.Switches = 0;
            item.DownSeconds = item.LastDown = 0;
        }
    }
}

/// <summary>How far a server is from the one the person chose; the nearer always goes first.</summary>
public enum EV2pnStandIn
{
    /// <summary>The person's own server.</summary>
    Home,

    /// <summary>Its country, its subscription.</summary>
    HomeCountry,

    /// <summary>Its country, another subscription.</summary>
    HomeCountryElsewhere,

    /// <summary>Another country of its subscription.</summary>
    OtherCountry,

    /// <summary>Another country, another subscription.</summary>
    OtherCountryElsewhere,

    /// <summary>
    /// A server in Russia, when the person did not choose one. It is a connection, but blocked sites stay blocked through
    /// it, so it is only better than none.
    /// </summary>
    LastResort,
}

public sealed record V2pnStandIn(ProfileItem Server, EV2pnStandIn Place, string? Country)
{
    /// <summary>In the country the person chose.</summary>
    public bool Near => Place is EV2pnStandIn.Home or EV2pnStandIn.HomeCountry or EV2pnStandIn.HomeCountryElsewhere;
}

/// <summary>The server the person chose, as far as it is known now.</summary>
public sealed record V2pnHome(string? Id, string? Country, string? SubId);

/// <summary>
/// V2pn: in what order other servers are asked, and which of those that answered is taken. Plain functions: the search
/// itself is <see cref="V2pnAlwaysOnSupervisor"/>.
/// </summary>
public static class V2pnAlwaysOnPlan
{
    /// <summary>Servers asked at once. One test core carries them all; more would only make the first answer slower.</summary>
    public const int WaveSize = 24;

    /// <summary>How many of the first wave come from the person's country; the rest show whether anything else works.</summary>
    public const int NearInFirstWave = 12;

    /// <summary>An answer slower than this is taken only when nothing quicker is there: the connection would crawl.</summary>
    public const int SlowMs = 2500;

    public static EV2pnStandIn PlaceOf(ProfileItem server, string? country, V2pnHome home)
    {
        if (server.IndexId == home.Id)
        {
            return EV2pnStandIn.Home;
        }
        var ownSub = string.Equals(server.Subid ?? string.Empty, home.SubId ?? string.Empty, StringComparison.Ordinal);
        if (home.Country.IsNotEmpty() && string.Equals(country, home.Country, StringComparison.OrdinalIgnoreCase))
        {
            return ownSub ? EV2pnStandIn.HomeCountry : EV2pnStandIn.HomeCountryElsewhere;
        }
        if (string.Equals(country, "RU", StringComparison.OrdinalIgnoreCase))
        {
            return EV2pnStandIn.LastResort;
        }
        return ownSub ? EV2pnStandIn.OtherCountry : EV2pnStandIn.OtherCountryElsewhere;
    }

    /// <summary>
    /// Whether a server can stand in at all. A group or a chain is one only when the person chose it: the others are made
    /// for single sites. A record without an address is a provider's notice in the list, and an address on this computer is
    /// another program's proxy, V2pn's own port among them.
    /// </summary>
    public static bool Usable(ProfileItem server, string? homeId, string? currentId)
    {
        if (server.IndexId.IsNullOrEmpty())
        {
            return false;
        }
        if (server.IndexId == homeId || server.IndexId == currentId)
        {
            return true;
        }
        if (server.ConfigType == EConfigType.Custom)
        {
            return V2pnCustomPing.CanTest(server);
        }
        if (server.ConfigType.IsComplexType() || server.Port <= 0)
        {
            return false;
        }
        var address = server.Address?.Trim();
        if (address.IsNullOrEmpty() || string.Equals(address, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }
        return !IPAddress.TryParse(address, out var ip)
            || !(IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any));
    }

    /// <summary>
    /// The servers to ask, in waves. The first one mixes: the server in use and the person's own, the best of the person's
    /// country, and one from each other country and subscription, so a country that is gone as a whole costs one wave, not
    /// all of them. Then everything else, the nearest first.
    /// </summary>
    /// <param name="delay">The last measured delay: above 0 it answered, 0 never tested, below 0 it did not answer.</param>
    /// <param name="resting">Failed a moment ago: goes after the others of its place, but is not left out.</param>
    public static List<List<V2pnStandIn>> Waves(V2pnHome home, string? currentId, IEnumerable<ProfileItem> all,
        Func<ProfileItem, string?> country, Func<ProfileItem, bool> hidden, Func<string, int> delay, Func<string, bool> resting)
    {
        var ordered = all
            .Where(p => Usable(p, home.Id, currentId) && (p.IndexId == currentId || p.IndexId == home.Id || !hidden(p)))
            .Select(p =>
            {
                var code = country(p);
                return new V2pnStandIn(p, PlaceOf(p, code, home), code);
            })
            .OrderBy(s => s.Place)
            .ThenBy(s => resting(s.Server.IndexId))
            .ThenBy(s => delay(s.Server.IndexId) switch { > 0 => 0, 0 => 1, _ => 2 })
            .ThenBy(s => delay(s.Server.IndexId))
            .ToList();
        if (ordered.Count == 0)
        {
            return [];
        }

        var first = new List<V2pnStandIn>();
        void Take(IEnumerable<V2pnStandIn> more, int upTo)
        {
            foreach (var s in more)
            {
                if (first.Count >= upTo)
                {
                    return;
                }
                if (!first.Contains(s))
                {
                    first.Add(s);
                }
            }
        }
        Take(ordered.Where(s => s.Server.IndexId == currentId || s.Place == EV2pnStandIn.Home), 2);
        Take(ordered.Where(s => s.Near), NearInFirstWave);
        Take(ordered.Where(s => !s.Near && s.Place != EV2pnStandIn.LastResort)
            .GroupBy(s => (s.Country, s.Server.Subid)).Select(g => g.First()), WaveSize);
        Take(ordered, WaveSize);

        var waves = new List<List<V2pnStandIn>> { first };
        waves.AddRange(ordered.Except(first).Chunk(WaveSize).Select(c => c.ToList()));
        return waves;
    }

    /// <summary>
    /// The servers that answered, the one to take first. The server in use comes before all of them when it answers a fresh
    /// core: then the running core is at fault, and a restart keeps the person where they were
    /// (<paramref name="mayRestart"/> is false once that was tried, or when the server keeps falling).
    /// </summary>
    public static List<V2pnStandIn> Rank(IEnumerable<V2pnStandIn> wave, IReadOnlyDictionary<string, int> answers, string? currentId,
        bool mayRestart, Func<string, bool> resting, Func<string, bool> flaky) =>
        wave.Where(s => answers.GetValueOrDefault(s.Server.IndexId) > 0 && (mayRestart || s.Server.IndexId != currentId))
            .OrderByDescending(s => s.Server.IndexId == currentId)
            .ThenBy(s => s.Place == EV2pnStandIn.LastResort)
            .ThenBy(s => resting(s.Server.IndexId))
            .ThenBy(s => answers[s.Server.IndexId] > SlowMs)
            .ThenBy(s => s.Place)
            .ThenBy(s => flaky(s.Server.IndexId))
            .ThenBy(s => answers[s.Server.IndexId])
            .ToList();
}

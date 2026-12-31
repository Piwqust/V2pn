namespace ServiceLib;

/// <summary>What the always-connected mode can and cannot count on while nobody is at the computer.</summary>
public enum EV2pnReadiness
{
    /// <summary>There are servers to move to: how many, in how many countries, from how many subscriptions.</summary>
    Spares,

    /// <summary>One server and nothing to move to.</summary>
    NoSpares,

    /// <summary>All of them come from one subscription, and end with it.</summary>
    OneSubscription,

    /// <summary>All of them are in one country.</summary>
    OneCountry,

    /// <summary>A subscription ends soon, or has ended.</summary>
    SubscriptionEnds,

    /// <summary>A subscription is nearly out of traffic.</summary>
    SubscriptionTraffic,

    /// <summary>The computer may fall asleep: the mode was told not to keep it awake.</summary>
    MaySleep,

    /// <summary>After a restart V2pn starts only once somebody signs in.</summary>
    SignIn,

    /// <summary>Sites or programs are pinned to a server that is the only one in its country: another country would stand in.</summary>
    PinnedAlone,

    /// <summary>Sites or programs are pinned to a server that is not there any more.</summary>
    PinnedToNothing,
}

/// <param name="Good">Nothing to do about it.</param>
/// <param name="Name">The subscription or the pin it is about.</param>
public sealed record V2pnReadiness(EV2pnReadiness What, bool Good, string? Name = null, int Servers = 0, int Countries = 0, int Subscriptions = 0,
    DateTimeOffset? Ends = null, long BytesLeft = 0);

/// <summary>
/// V2pn: what is worth knowing before leaving a computer alone for days. Everything here is known already; nothing is
/// asked of the network.
/// </summary>
public static class V2pnAlwaysOnReadiness
{
    /// <summary>A subscription that ends within this time is named: a trip is rarely longer.</summary>
    public static readonly TimeSpan EndsSoon = TimeSpan.FromDays(14);

    public static List<V2pnReadiness> Look(Config config, IReadOnlyList<ProfileItem> servers, Func<ProfileItem, string?> country,
        IReadOnlyList<SubItem> subs, Func<string, SubInfoItem?> info, Func<SubItem, string> subName, DateTimeOffset now, bool? signsInByItself,
        Func<ProfileItem, IReadOnlyList<ProfileItem>> members)
    {
        var found = new List<V2pnReadiness>();
        var usable = servers.Where(s => V2pnAlwaysOnPlan.Usable(s, null, null)).ToList();
        var countries = usable.Select(country).Where(c => c.IsNotEmpty()).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var sources = usable.Select(s => s.Subid ?? string.Empty).Distinct().Count();
        if (usable.Count <= 1)
        {
            found.Add(new(EV2pnReadiness.NoSpares, false));
        }
        else
        {
            found.Add(new(EV2pnReadiness.Spares, true, null, usable.Count, countries, sources));
            if (sources == 1)
            {
                found.Add(new(EV2pnReadiness.OneSubscription, false));
            }
            if (countries == 1)
            {
                found.Add(new(EV2pnReadiness.OneCountry, false));
            }
        }

        foreach (var sub in subs.Where(s => s.Enabled && s.Id.IsNotEmpty()))
        {
            if (info(sub.Id) is not { HasUserInfo: true } about)
            {
                continue;
            }
            if (about.Expire > 0 && DateTimeOffset.FromUnixTimeSeconds(about.Expire) is var ends && ends - now < EndsSoon)
            {
                found.Add(new(EV2pnReadiness.SubscriptionEnds, false, subName(sub), Ends: ends));
            }
            var left = about.Total - about.Upload - about.Download;
            if (about.Total > 0 && left < about.Total / 10)
            {
                found.Add(new(EV2pnReadiness.SubscriptionTraffic, false, subName(sub), BytesLeft: Math.Max(0, left)));
            }
        }

        if (V2pnKeepAwake.Supported && !V2pnAlwaysOn.Item(config).KeepAwake)
        {
            found.Add(new(EV2pnReadiness.MaySleep, false));
        }
        if (signsInByItself is { } signsIn)
        {
            found.Add(new(EV2pnReadiness.SignIn, signsIn));
        }
        foreach (var pin in V2pnPins.All(config).Where(V2pnPins.IsUsable))
        {
            var target = servers.FirstOrDefault(s => s.IndexId == pin.ServerId) ?? servers.FirstOrDefault(s => s.Remarks == pin.ServerName);
            var own = target == null ? [] : target.ConfigType.IsGroupType() ? members(target) : [target];
            if (own.Count == 0)
            {
                found.Add(new(EV2pnReadiness.PinnedToNothing, false, V2pnPins.Label(pin)));
                continue;
            }
            var places = own.Select(country).Where(c => c.IsNotEmpty()).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (usable.Count(s => country(s) is { Length: > 0 } c && places.Contains(c)) <= 1 && own.Count == 1)
            {
                found.Add(new(EV2pnReadiness.PinnedAlone, false, V2pnPins.Label(pin)));
            }
        }
        return found;
    }

    /// <summary>Windows is set to sign in without a password after it starts; null where that is not known.</summary>
    public static bool? SignsInByItself()
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", false);
            return key?.GetValue("AutoAdminLogon") as string == "1";
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnAlwaysOnReadiness), ex);
            return null;
        }
    }
}

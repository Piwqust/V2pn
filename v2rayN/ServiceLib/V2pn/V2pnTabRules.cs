namespace ServiceLib;

/// <summary>How the provider's subscription stands, as far as V2pn can tell from the subscription itself.</summary>
public enum V2pnTabSub
{
    Ok,

    /// <summary>The tab is here and no subscription of the provider is.</summary>
    Guest,
    Over,
    OutOfTraffic,

    /// <summary>The panel answers and sends no servers, though the term and the traffic are not used up.</summary>
    Paused,

    /// <summary>The link answers "not found", again and again.</summary>
    LinkGone,
    DeviceLimit,
    DeviceRefused,
}

/// <summary>A payment V2pn waits for (<see cref="V2pnPaymentWatch"/>). V2pn never takes money: it opens the provider's page.</summary>
public enum V2pnTabPayment
{
    None,
    Waiting,
    Late,
    Arrived,
}

/// <summary>What a button of V2pn's in a provider's tab does.</summary>
public enum V2pnTabDo
{
    Connect,
    Pay,

    /// <summary>The payment page again: the same payment, not a second one.</summary>
    ReopenPayment,
    StopWaiting,
    Cabinet,
    Support,

    /// <summary>Asks the provider's site and the network again.</summary>
    Check,
    SignIn,
    Hide,
    UpdateApp,

    /// <summary>What V2pn's own header offers for the problem it names.</summary>
    AppFix,
}

/// <summary>What the line over the provider's screens is about.</summary>
public enum V2pnTabSays
{
    Offline,
    PaymentArrived,
    WaitingForPayment,
    PaymentLate,
    LinkGone,
    Paused,
    DeviceRefused,
    Over,
    OutOfTraffic,
    DeviceLimit,

    /// <summary>What V2pn's own header says is wrong with the connection, in its words.</summary>
    Problem,
    EndsSoon,
    LowTraffic,
    Stale,
    NeedsNewer,
    Elsewhere,

    /// <summary>The system proxy is left alone: only programs set up for V2pn's port go through the server.</summary>
    LocalOnly,
}

public enum V2pnTabTone
{
    Info,
    Ok,
    Warn,
    Stop,
}

public sealed record V2pnTabNotice(V2pnTabSays Says, V2pnTabTone Tone, V2pnTabDo? Main = null, V2pnTabDo? More = null);

/// <summary>Everything the rules look at.</summary>
public sealed record V2pnTabState
{
    public V2pnTabSub Sub { get; init; }

    public bool Online { get; init; } = true;

    /// <summary>The connection is on (or coming up) through this provider's server: its button switches it off, whatever else is wrong.</summary>
    public bool Connected { get; init; }

    /// <summary>V2pn's own header names something wrong with the connection.</summary>
    public bool Problem { get; init; }

    public V2pnTabPayment Payment { get; init; }

    /// <summary>Whole days to the end; null when there is no end or the provider did not say.</summary>
    public int? Days { get; init; }

    /// <summary>The share of the traffic left, 0 to 1; null when it is not limited or the provider did not say.</summary>
    public double? Left { get; init; }

    public bool HasPay { get; init; }

    public bool HasCabinet { get; init; }

    public bool HasSupport { get; init; }

    /// <summary>The provider's site has not answered for a while: what is shown is what it said last.</summary>
    public bool Stale { get; init; }

    public bool NeedsNewer { get; init; }

    /// <summary>The connection is on through a server that is not this provider's.</summary>
    public bool Elsewhere { get; init; }

    /// <summary>The connection works, and the computer's programs do not use it by themselves (the person's own setting).</summary>
    public bool LocalOnly { get; init; }
}

/// <summary>
/// What V2pn itself says and offers in a provider's tab. The provider decides how its tab looks; what is wrong, and what
/// the main button does about it, is V2pn's, so that a person never gets a Connect that cannot work or a Renew while a
/// payment is already on its way. Pure: the window words it (L.Tab.cs) and runs the buttons.
/// </summary>
public static class V2pnTabRules
{
    /// <summary>The reminder shows from this many days before the end.</summary>
    public const int SoonDays = V2pnSubDefaults.ExpiryDays;

    /// <summary>...and from this share of the traffic left.</summary>
    public const double LowShare = 0.1;

    /// <summary>One "not found" means nothing; so many in a row do.</summary>
    public const int GoneAfter = 3;

    /// <summary>An empty answer is the provider's word, but a panel being restarted gives one too.</summary>
    public const int PausedAfter = 2;

    /// <summary>The connection of a subscription as its last answers describe it; <see cref="V2pnTabSub.Guest"/> is for the caller to know.</summary>
    public static V2pnTabSub SubOf(SubInfoItem? info, DateTimeOffset now)
    {
        if (info == null)
        {
            return V2pnTabSub.Ok;
        }
        switch (info.LastResult)
        {
            case EV2pnSubUpdateResult.DeviceLimit:
                return V2pnTabSub.DeviceLimit;
            case EV2pnSubUpdateResult.DeviceNotAccepted:
                return V2pnTabSub.DeviceRefused;
            case EV2pnSubUpdateResult.Unreachable when info.FailedInRow >= GoneAfter && info.LastResultDetail is "HTTP 404" or "HTTP 410":
                return V2pnTabSub.LinkGone;
        }
        if (info.HasUserInfo && info.Expire > 0 && info.Expire <= now.ToUnixTimeSeconds())
        {
            return V2pnTabSub.Over;
        }
        if (LeftOf(info) <= 0)
        {
            return V2pnTabSub.OutOfTraffic;
        }
        return info.LastResult == EV2pnSubUpdateResult.Empty && info.FailedInRow >= PausedAfter ? V2pnTabSub.Paused : V2pnTabSub.Ok;
    }

    /// <summary>The share of the traffic left; null when it is not limited or not told.</summary>
    public static double? LeftOf(SubInfoItem? info) =>
        info is { HasUserInfo: true, Total: > 0 } ? Math.Clamp(1 - (((double)info.Upload + info.Download) / info.Total), 0, 1) : null;

    /// <summary>Whole days to the end, as the subscription's row counts them; null without an end.</summary>
    public static int? DaysOf(SubInfoItem? info, DateTimeOffset now) =>
        info is { HasUserInfo: true, Expire: > 0 and <= 253_402_300_799 }
            ? (int)Math.Max(0, (DateTimeOffset.FromUnixTimeSeconds(info.Expire) - now).TotalDays)
            : null;

    /// <summary>Where "Renew" leads: the payment page, else the cabinet, else support; null when the provider gave none of them.</summary>
    public static V2pnTabDo? Renew(V2pnTabState s) =>
        s.HasPay ? V2pnTabDo.Pay : s.HasCabinet ? V2pnTabDo.Cabinet : s.HasSupport ? V2pnTabDo.Support : null;

    /// <summary>A payment is open or on its way: every button that would start one does this instead. Null when there is none.</summary>
    public static V2pnTabDo? Payment(V2pnTabState s) => s.Payment switch
    {
        V2pnTabPayment.Waiting => V2pnTabDo.ReopenPayment,
        V2pnTabPayment.Late => V2pnTabDo.Check,
        _ => null,
    };

    /// <summary>What the main button does instead of connecting, when connecting cannot help; null when it connects (or disconnects).</summary>
    public static V2pnTabDo? Instead(V2pnTabState s)
    {
        if (s.Connected)
        {
            return null;
        }
        if (!s.Online)
        {
            return V2pnTabDo.Check;
        }
        return s.Sub switch
        {
            V2pnTabSub.Guest or V2pnTabSub.LinkGone => V2pnTabDo.SignIn,
            V2pnTabSub.Paused or V2pnTabSub.DeviceRefused => s.HasSupport ? V2pnTabDo.Support : V2pnTabDo.Check,
            V2pnTabSub.Over or V2pnTabSub.OutOfTraffic => Payment(s) ?? Renew(s) ?? V2pnTabDo.Check,
            V2pnTabSub.DeviceLimit => s.HasCabinet ? V2pnTabDo.Cabinet : s.HasSupport ? V2pnTabDo.Support : V2pnTabDo.Check,
            _ => null,
        };
    }

    /// <summary>The one line over the provider's screens, the most important first; null when all is well.</summary>
    public static V2pnTabNotice? Notice(V2pnTabState s)
    {
        V2pnTabDo? support = s.HasSupport ? V2pnTabDo.Support : null;
        if (s.Sub == V2pnTabSub.Guest)
        {
            return null;
        }
        if (!s.Online)
        {
            return new(V2pnTabSays.Offline, V2pnTabTone.Stop);
        }
        switch (s.Payment)
        {
            case V2pnTabPayment.Arrived:
                return new(V2pnTabSays.PaymentArrived, V2pnTabTone.Ok, s.Connected ? V2pnTabDo.Hide : V2pnTabDo.Connect, s.Connected ? null : V2pnTabDo.Hide);
            case V2pnTabPayment.Waiting:
                return new(V2pnTabSays.WaitingForPayment, V2pnTabTone.Info, V2pnTabDo.ReopenPayment, V2pnTabDo.StopWaiting);
            case V2pnTabPayment.Late:
                return new(V2pnTabSays.PaymentLate, V2pnTabTone.Warn, support ?? V2pnTabDo.Check, support == null ? V2pnTabDo.StopWaiting : V2pnTabDo.Check);
        }
        switch (s.Sub)
        {
            case V2pnTabSub.LinkGone:
                return new(V2pnTabSays.LinkGone, V2pnTabTone.Stop, V2pnTabDo.SignIn, support);
            case V2pnTabSub.Paused:
                return new(V2pnTabSays.Paused, V2pnTabTone.Stop, support ?? V2pnTabDo.Check, support == null ? null : V2pnTabDo.Check);
            case V2pnTabSub.DeviceRefused:
                return new(V2pnTabSays.DeviceRefused, V2pnTabTone.Stop, support ?? V2pnTabDo.Check, support == null ? null : V2pnTabDo.Check);
            case V2pnTabSub.Over:
                return new(V2pnTabSays.Over, V2pnTabTone.Stop, Renew(s) ?? V2pnTabDo.Check, Renew(s) == null ? null : V2pnTabDo.Check);
            case V2pnTabSub.OutOfTraffic:
                return new(V2pnTabSays.OutOfTraffic, V2pnTabTone.Stop, Renew(s) ?? V2pnTabDo.Check, Renew(s) == null ? null : V2pnTabDo.Check);
            case V2pnTabSub.DeviceLimit:
                var where = s.HasCabinet ? V2pnTabDo.Cabinet : support;
                return new(V2pnTabSays.DeviceLimit, V2pnTabTone.Stop, where ?? V2pnTabDo.Check, where == null ? null : V2pnTabDo.Check);
        }
        if (s.Problem)
        {
            return new(V2pnTabSays.Problem, V2pnTabTone.Stop, V2pnTabDo.AppFix, support);
        }
        if (s.Days <= SoonDays)
        {
            return new(V2pnTabSays.EndsSoon, V2pnTabTone.Warn, Renew(s), V2pnTabDo.Hide);
        }
        if (s.Left <= LowShare)
        {
            return new(V2pnTabSays.LowTraffic, V2pnTabTone.Warn, Renew(s), V2pnTabDo.Hide);
        }
        if (s.Stale)
        {
            return new(V2pnTabSays.Stale, V2pnTabTone.Info, V2pnTabDo.Check, V2pnTabDo.Hide);
        }
        if (s.Elsewhere)
        {
            return new(V2pnTabSays.Elsewhere, V2pnTabTone.Info, V2pnTabDo.Connect);
        }
        if (s.LocalOnly)
        {
            return new(V2pnTabSays.LocalOnly, V2pnTabTone.Info, V2pnTabDo.Hide);
        }
        return s.NeedsNewer ? new(V2pnTabSays.NeedsNewer, V2pnTabTone.Info, V2pnTabDo.UpdateApp, V2pnTabDo.Hide) : null;
    }
}

/// <summary>
/// Waits for a payment made on the provider's page. V2pn learns of it only from the subscription: the term moves on or
/// the traffic grows. It asks often at first, says the payment is late after <see cref="Patience"/>, and keeps looking for
/// a day. Pure: the caller asks the panel when <see cref="Due"/> says so.
/// </summary>
public sealed class V2pnPaymentWatch
{
    public static readonly TimeSpan Patience = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan GiveUp = TimeSpan.FromDays(1);
    public static readonly TimeSpan OftenEvery = TimeSpan.FromSeconds(20);
    public static readonly TimeSpan RarelyEvery = TimeSpan.FromMinutes(5);

    private DateTimeOffset _since;
    private DateTimeOffset _asked;
    private (long Expire, long Total, long Used) _before;

    public V2pnTabPayment State { get; private set; }

    private static (long Expire, long Total, long Used) Of(SubInfoItem? info) =>
        info is { HasUserInfo: true } ? (info.Expire, info.Total, info.Upload + info.Download) : default;

    /// <summary>The payment page was opened. Opening it again does not start over what is compared.</summary>
    public void Opened(SubInfoItem? info, DateTimeOffset now)
    {
        if (State is V2pnTabPayment.None or V2pnTabPayment.Arrived)
        {
            _before = Of(info);
        }
        _since = _asked = now;
        State = V2pnTabPayment.Waiting;
    }

    public void Stop() => State = V2pnTabPayment.None;

    /// <summary>The person is back from the payment page: the next <see cref="Due"/> says yes at once.</summary>
    public void Soon() => _asked = default;

    /// <summary>Whether to ask the panel now; a yes counts as asked.</summary>
    public bool Due(DateTimeOffset now)
    {
        if (State is not (V2pnTabPayment.Waiting or V2pnTabPayment.Late) || now - _asked < (State == V2pnTabPayment.Waiting ? OftenEvery : RarelyEvery))
        {
            return false;
        }
        _asked = now;
        return true;
    }

    /// <summary>Compares what the subscription says now with what it said before the payment.</summary>
    public V2pnTabPayment Look(SubInfoItem? info, DateTimeOffset now)
    {
        if (State is not (V2pnTabPayment.Waiting or V2pnTabPayment.Late))
        {
            return State;
        }
        var after = Of(info);
        if (info is { HasUserInfo: true } && Grew(_before, after))
        {
            return State = V2pnTabPayment.Arrived;
        }
        if (now - _since > GiveUp)
        {
            return State = V2pnTabPayment.None;
        }
        return State = now - _since > Patience ? V2pnTabPayment.Late : V2pnTabPayment.Waiting;
    }

    // An hour: panels that count the term from "now" move it by seconds on every answer.
    private static bool Grew((long Expire, long Total, long Used) before, (long Expire, long Total, long Used) after) =>
        (before.Expire > 0 && (after.Expire == 0 || after.Expire > before.Expire + 3600))
        || (before.Total > 0 && (after.Total == 0 || after.Total > before.Total))
        // A new period with the same limit starts its count again.
        || (before.Total > 0 && after.Used < before.Used);
}

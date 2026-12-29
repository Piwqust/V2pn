namespace ServiceLib;

public sealed class V2pnRouteProfile
{
    public string Name { get; set; } = "";
    public string Preset { get; set; } = "";
    public bool BlockAds { get; set; }
    public List<V2pnSiteRule> Sites { get; set; } = [];
    public List<V2pnAppRule> Direct { get; set; } = [];
    public List<V2pnAppRule> Proxy { get; set; } = [];
}

public sealed class V2pnTemporaryRoute
{
    public string Target { get; set; } = "";
    public bool Program { get; set; }
    public bool Direct { get; set; }
    public long Until { get; set; }
}

public enum EV2pnRouteSource { Pin, TemporaryProgram, Program, TemporarySite, Site, Provider, Custom, Preset }
public sealed record V2pnRouteHint(EV2pnRouteSource Source, string Match, bool? Direct = null, string? PinId = null);

/// <summary>Temporary overrides live only in generated core configurations. A crash or restart leaves no
/// stale overrides in SQLite. Process routes have priority over sites, just as in the stored presets.</summary>
public static class V2pnRoutePlan
{
    public static bool BuiltIn(string? id) => id is "v2pn-all" or "v2pn-ru-direct" or "v2pn-blocked-only";
    private static string Key(string value, bool app) => app ? V2pnPresetRules.ProgramKey(value) : value;
    private static string? Normalize(string value, bool app) => app ? V2pnPresetRules.NormalizeProgram(value) : V2pnPresetRules.NormalizeDomain(value);
    private static bool Matches(string? domain, string target, bool children) => domain == target ||
        (children && domain?.EndsWith("." + target, StringComparison.OrdinalIgnoreCase) == true);

    public static V2pnRouteProfile Snapshot(UIItem ui, string preset, string name) => new()
    {
        Name = name,
        Preset = preset,
        BlockAds = ui.V2pnBlockAds,
        Sites = CopySites(ui.V2pnSiteRules),
        Direct = CopyApps(ui.V2pnDirectApps),
        Proxy = CopyApps(ui.V2pnProxyApps)
    };

    private static List<V2pnSiteRule> CopySites(List<V2pnSiteRule>? sites) => (sites ?? [])
        .Select(s => new V2pnSiteRule { Domain = s.Domain, Subdomains = s.Subdomains, Direct = s.Direct }).ToList();
    private static List<V2pnAppRule> CopyApps(List<V2pnAppRule>? apps) => (apps ?? [])
        .Select(a => new V2pnAppRule { Process = a.Process }).ToList();

    public static void Restore(UIItem ui, V2pnRouteProfile profile)
    {
        ui.V2pnBlockAds = profile.BlockAds;
        ui.V2pnSiteRules = CopySites(profile.Sites);
        ui.V2pnDirectApps = CopyApps(profile.Direct);
        ui.V2pnProxyApps = CopyApps(profile.Proxy);
    }

    private static bool Valid(V2pnTemporaryRoute? rule) => rule is { Until: > 0 and <= 253402300799, Target.Length: > 0 }
        && Normalize(rule.Target, rule.Program) == rule.Target;

    public static bool Expire(UIItem ui, long now) => Expire(ui, now, out _);

    public static bool Expire(UIItem ui, long now, out List<V2pnTemporaryRoute> expired)
    {
        expired = [];
        if (ui.V2pnTemporaryRoutes is not { Count: > 0 } timers) return false;
        var remaining = new List<V2pnTemporaryRoute>();
        foreach (var t in timers)
        {
            if (!Valid(t)) continue;
            (t.Until > now ? remaining : expired).Add(t);
        }
        if (remaining.Count == timers.Count) return false;
        ui.V2pnTemporaryRoutes = remaining;
        return true;
    }

    // Rules already expired at startup were never loaded. Neither were process rules in proxy
    // mode nor site rules on an Xray connection using its subscription's routing.
    public static bool NeedsReload(IEnumerable<V2pnTemporaryRoute> expired, long startedAt, bool tun, bool provider) =>
        expired.Any(t => t.Until > startedAt && (t.Program ? tun : !provider));

    public static bool Set(UIItem ui, string target, bool program, bool direct, long now, int minutes)
    {
        if (Normalize(target, program) is not { } name || minutes is < 0 or > 1440) return false;
        var key = Key(name, program);
        var temporary = (ui.V2pnTemporaryRoutes ?? []).Where(t => Valid(t) && t.Until > now &&
            (t.Program != program || Key(t.Target, program) != key)).ToList();
        if (minutes > 0)
        {
            if (temporary.Count >= 100) return false;
            temporary.Add(new() { Target = name, Program = program, Direct = direct, Until = now + minutes * 60L });
        }
        else if (program)
        {
            var bypass = (ui.V2pnDirectApps ?? []).Where(a => Key(a.Process, true) != key).ToList();
            var via = (ui.V2pnProxyApps ?? []).Where(a => Key(a.Process, true) != key).ToList();
            if ((direct ? bypass : via).Count >= V2pnPresetRules.MaxApps) return false;
            (direct ? bypass : via).Add(new() { Process = name });
            ui.V2pnDirectApps = bypass;
            ui.V2pnProxyApps = via;
        }
        else
        {
            if (ui.V2pnSiteRules is { Count: >= V2pnPresetRules.MaxSites } sites && sites.All(s => s.Domain != name)) return false;
            ui.V2pnSiteRules = V2pnPresetRules.With(ui.V2pnSiteRules, new V2pnSiteRule { Domain = name, Direct = direct });
        }
        ui.V2pnTemporaryRoutes = temporary;
        return true;
    }

    public static IEnumerable<V2pnTemporaryRoute> Active(UIItem ui, long now) =>
        (ui.V2pnTemporaryRoutes ?? []).Where(t => Valid(t) && t.Until > now).Reverse();

    // Build an effective rule list from a copy, keeping the permanent rules in the existing SQLite item.
    public static RoutingItem? Effective(RoutingItem? original, UIItem ui, long now)
    {
        if (original == null || !BuiltIn(original.Id)) return original;
        var temporary = Active(ui, now).ToList();
        if (temporary.Count == 0 && ui.V2pnProxyApps is not { Count: > 0 }) return original;
        var rules = JsonUtils.Deserialize<List<RulesItem>>(original.RuleSet) ?? [];
        var extra = new List<RulesItem>();
        foreach (var t in temporary.Where(t => t.Program))
        {
            extra.Add(ProgramRule([t.Target], t.Direct));
        }
        var via = (ui.V2pnProxyApps ?? []).Select(a => V2pnPresetRules.NormalizeProgram(a.Process)).OfType<string>().ToList();
        if (via.Count > 0) extra.Add(ProgramRule(via, false));
        var siteRules = temporary.Where(t => !t.Program).Select(t => new RulesItem
        {
            OutboundTag = t.Direct ? Global.DirectTag : Global.ProxyTag,
            Domain = ["domain:" + t.Target], Enabled = true,
        }).ToList();
        if (extra.Count == 0 && siteRules.Count == 0) return original;
        var copy = JsonUtils.DeepCopy(original) ?? throw new InvalidOperationException("RoutingItem");
        rules.InsertRange(0, extra);
        // Existing process bypasses keep precedence even over a temporary site override.
        rules.InsertRange(rules.TakeWhile(V2pnPresetRules.IsAppRule).Count(), siteRules);
        copy.RuleSet = JsonUtils.Serialize(rules, false);
        copy.RuleNum = rules.Count;
        return copy;
    }

    private static RulesItem ProgramRule(List<string> programs, bool direct) => new()
    {
        Process = V2pnPins.ProgramNames(programs),
        OutboundTag = direct ? Global.DirectTag : Global.ProxyTag,
        Remarks = V2pnPresetRules.AppsRemarks,
        Enabled = true
    };

    // Preview only explicit local rules. Geo and provider decisions require runtime DNS or core data.
    public static V2pnRouteHint Explain(UIItem ui, string? preset, bool tun, bool provider, string? site,
        string? process, IEnumerable<V2pnPin> pins, long now)
    {
        var domain = V2pnPresetRules.NormalizeDomain(site);
        var app = tun && V2pnPresetRules.NormalizeProgram(process) is { } exe ? Key(exe, true) : null;
        foreach (var pin in pins.Where(V2pnPins.IsUsable))
        {
            var names = V2pnPins.ProgramNames(pin.Programs);
            var domains = V2pnPins.SiteNames(pin.Sites);
            var processHits = names.Any(p => Key(p, true) == app);
            var siteHits = domains.Any(d => d.StartsWith("domain:", StringComparison.Ordinal) ? Matches(domain, d[7..], true)
                : d.StartsWith("full:", StringComparison.Ordinal) && Matches(domain, d[5..], false));
            if (processHits || siteHits) return new(EV2pnRouteSource.Pin, V2pnPins.Label(pin), null, pin.Id);
        }
        if (!BuiltIn(preset)) return new(provider ? EV2pnRouteSource.Provider : EV2pnRouteSource.Custom, "");
        var active = Active(ui, now).ToArray();
        if (active.FirstOrDefault(t => t.Program && Key(t.Target, true) == app) is { } timedApp)
            return new(EV2pnRouteSource.TemporaryProgram, timedApp.Target, timedApp.Direct);
        if (ui.V2pnProxyApps?.FirstOrDefault(a => Key(a.Process, true) == app) is { } via)
            return new(EV2pnRouteSource.Program, via.Process, false);
        if (ui.V2pnDirectApps?.FirstOrDefault(a => Key(a.Process, true) == app) is { } direct)
            return new(EV2pnRouteSource.Program, direct.Process, true);
        if (provider) return new(EV2pnRouteSource.Provider, "");
        if (active.FirstOrDefault(t => !t.Program && Matches(domain, t.Target, true)) is { } timedSite)
            return new(EV2pnRouteSource.TemporarySite, timedSite.Target, timedSite.Direct);
        var rule = ui.V2pnSiteRules?.Where(s => Matches(domain, s.Domain, s.Subdomains)).OrderByDescending(s => s.Direct).FirstOrDefault();
        if (rule != null) return new(EV2pnRouteSource.Site, rule.Domain, rule.Direct);
        return new(EV2pnRouteSource.Preset, preset!, preset == "v2pn-all" ? false : null);
    }
}

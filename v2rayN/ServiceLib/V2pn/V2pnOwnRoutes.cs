namespace ServiceLib;

/// <summary>A server V2pn put in the place of the one that a pin or a rule names.</summary>
public class V2pnRouteStandIn
{
    /// <summary>Whose place it is (<see cref="V2pnOwnRoute.Key"/>).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>What the pin or the rule named then. When the person names another server, this stand-in is over.</summary>
    public string For { get; set; } = string.Empty;

    public string ServerId { get; set; } = string.Empty;
}

/// <summary>Programs or sites that go through a server of their own, whatever server is selected.</summary>
/// <param name="Key">The pin's or the rule's own mark.</param>
/// <param name="For">What the person named, for <see cref="V2pnRouteStandIn.For"/>.</param>
/// <param name="Name">What the person calls it: "Claude".</param>
/// <param name="Home">The server the person chose for it and its country.</param>
/// <param name="ServerId">The server it goes through now; null when there is none, and it follows the ordinary rules.</param>
/// <param name="StandIn">That is not the person's own one.</param>
public sealed record V2pnOwnRoute(string Key, string For, string Name, V2pnHome Home, string? ServerId, bool StandIn);

/// <summary>V2pn moved a program or a site to another server by itself.</summary>
/// <param name="Home">Back in the country the person chose.</param>
public sealed record V2pnRouteMove(string Name, ProfileItem? From, ProfileItem To, bool Home);

/// <summary>
/// V2pn: what the always-connected mode does for pinned programs and sites (<see cref="V2pnPins"/>) and for rules that name
/// a server. The connection of the selected server says nothing about them: Claude pinned to Germany is cut off when that
/// German server dies, while everything else works. So each of them is asked for on its own through the running core, and a
/// server that went silent gets a stand-in, by the same order as the selected one. The person's pins and rules are not
/// changed: the stand-in is remembered beside them, counts only while the mode is on, and is put in when the core's
/// configuration is made.
/// </summary>
public static class V2pnOwnRoutes
{
    public static readonly EventChannel<V2pnRouteMove> Moved = new();

    private static string PinKey(V2pnPin pin) => "pin:" + pin.Id;

    private static string PinFor(V2pnPin pin) => $"{pin.ServerId}|{pin.ServerName}";

    private static string RuleKey(string tag) => "rule:" + tag;

    /// <summary>The server that stands in for a pin's own one now; null when the pin goes its own way.</summary>
    public static Task<ProfileItem?> StandInAsync(Config config, V2pnPin pin) => StandInAsync(config, PinKey(pin), PinFor(pin));

    /// <summary>The same for a rule that names a server by its name.</summary>
    public static Task<ProfileItem?> StandInAsync(Config config, string ruleTag) => StandInAsync(config, RuleKey(ruleTag), ruleTag);

    private static async Task<ProfileItem?> StandInAsync(Config config, string key, string named) =>
        V2pnAlwaysOn.On(config) && Kept(V2pnAlwaysOn.Item(config), key, named) is { } kept ? await ConfigDbQuery.GetProfileItem(kept.ServerId) : null;

    internal static V2pnRouteStandIn? Kept(V2pnAlwaysOnItem item, string key, string named) =>
        item.Routes?.FirstOrDefault(r => r.Key == key && r.For == named);

    /// <summary>Remembers the stand-in, or forgets it (null).</summary>
    internal static void Keep(V2pnAlwaysOnItem item, V2pnOwnRoute route, string? serverId)
    {
        // A new list: the configuration of a core may be in the making on another thread.
        var others = (item.Routes ?? []).Where(r => r.Key != route.Key).ToList();
        if (serverId.IsNotEmpty())
        {
            others.Add(new() { Key = route.Key, For = route.For, ServerId = serverId! });
        }
        item.Routes = others.Count > 0 ? others : null;
    }

    /// <summary>All of them, as the settings have them now.</summary>
    /// <param name="ruleSet">The rules of the active route.</param>
    public static async Task<List<V2pnOwnRoute>> AllAsync(Config config, string? ruleSet, Func<ProfileItem, string?> country)
    {
        var found = new List<V2pnOwnRoute>();
        foreach (var pin in V2pnPins.All(config).Where(V2pnPins.IsUsable))
        {
            found.Add(await OneAsync(config, PinKey(pin), PinFor(pin), V2pnPins.Label(pin), await V2pnPins.FindServerAsync(pin), pin.ServerName, country));
        }
        foreach (var tag in Tags(JsonUtils.Deserialize<List<RulesItem>>(ruleSet)))
        {
            found.Add(await OneAsync(config, RuleKey(tag), tag, tag, await ConfigDbQuery.GetProfileItemViaRemarks(tag), tag, country));
        }
        return found;
    }

    private static IEnumerable<string> Tags(IEnumerable<RulesItem>? rules) => (rules ?? [])
        .Where(r => r.Enabled && r.OutboundTag.IsNotEmpty() && !Global.OutboundTags.Contains(r.OutboundTag!)).Select(r => r.OutboundTag!).Distinct();

    private static async Task<V2pnOwnRoute> OneAsync(Config config, string key, string named, string name, ProfileItem? own, string? ownName,
        Func<ProfileItem, string?> country)
    {
        var members = own == null ? [] : await MembersAsync(own);
        // A group whose servers are all gone is no server either.
        var alive = own != null && (!own.ConfigType.IsGroupType() || members.Count > 0);
        // The country of a server that is gone is still in its name; a group is where its servers are, and its own name
        // ("AG") says nothing about that.
        var place = own?.ConfigType.IsGroupType() == true ? members.Select(country).FirstOrDefault(c => c.IsNotEmpty())
            : country(own ?? new ProfileItem { Remarks = ownName ?? string.Empty });
        var standIn = await StandInAsync(config, key, named);
        return new(key, named, name, new(alive ? own!.IndexId : null, place, own?.Subid), standIn?.IndexId ?? (alive ? own!.IndexId : null), standIn != null);
    }

    /// <summary>The cores can take the server for a single program: the main one, and the helper that runs the tunnel for it.</summary>
    public static bool CanCarry(ProfileItem server, ECoreType main, bool helper) => server.ConfigType != EConfigType.Custom
        && NodeValidator.Validate(server, main).Success && (!helper || NodeValidator.Validate(server, ECoreType.sing_box).Success);

    /// <summary>The servers of a group that are still there.</summary>
    public static async Task<List<ProfileItem>> MembersAsync(ProfileItem group)
    {
        if (!group.ConfigType.IsGroupType())
        {
            return [];
        }
        var members = new List<ProfileItem>();
        foreach (var id in Utils.String2List(group.GetProtocolExtra().ChildItems) ?? [])
        {
            if (await ConfigDbQuery.GetProfileItem(id) is { } member)
            {
                members.Add(member);
            }
        }
        if (group.GetProtocolExtra().SubChildItems is { Length: > 0 } subId)
        {
            members.AddRange(await ConfigDbQuery.ProfileItems(subId == "self" ? group.Subid : subId) ?? []);
        }
        return members.Where(m => !m.ConfigType.IsComplexType()).ToList();
    }

    /// <summary>
    /// The routes a core is started with, each with the user name its check port knows it by: a request under that name goes
    /// the way the program or the site goes. Null while the mode is off: the configuration is then as it always was.
    /// </summary>
    public static IReadOnlyDictionary<string, string>? Users(CoreConfigContext context) => !V2pnAlwaysOn.On(context.AppConfig) ? null
        : Tags(JsonUtils.Deserialize<List<RulesItem>>(context.RoutingItem?.RuleSet)).Where(tag => context.AllProxiesMap.ContainsKey($"remark:{tag}"))
            .Select((tag, index) => (tag, index)).ToDictionary(r => r.tag, r => $"route{r.index}");

    /// <summary>The tag its rule has in the core's configuration.</summary>
    public static string Tag(V2pnOwnRoute route) => route.Key.StartsWith("pin:", StringComparison.Ordinal)
        ? V2pnPins.TagPrefix + route.ServerId : route.For;
}

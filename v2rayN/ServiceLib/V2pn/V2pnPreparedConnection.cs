namespace ServiceLib;

/// <summary>Configuration bytes stay in memory between verification and activation. No backup file with the
/// server's credentials is left on disk, and a retry installs the exact pair that preflight checked.</summary>
internal sealed class V2pnPreparedCore(ECoreType type, bool tunnel, bool displayLog, int port, byte[] bytes)
{
    internal ECoreType Type { get; } = type;
    internal bool Tunnel { get; } = tunnel;
    internal bool DisplayLog { get; } = displayLog;
    internal int Port { get; } = port;

    internal async Task InstallAsync(string filename)
    {
        var path = Utils.GetBinConfigPath(filename);
        var stage = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllBytesAsync(stage, bytes);
            File.Move(stage, path, overwrite: true);
        }
        finally
        {
            Remove(stage);
        }
    }

    internal static void Remove(string path)
    {
        try { File.Delete(path); }
        catch (Exception ex) { Logging.SaveLog($"V2pn: failed to remove a staged core configuration ({ex.GetType().Name})"); }
    }
}

internal sealed class V2pnPreparedConnection(V2pnPreparedCore main, V2pnPreparedCore? helper, string summary,
    AvailabilityProbeEndpoint? probe, string? scope)
{
    internal V2pnPreparedCore Main { get; } = main;
    internal V2pnPreparedCore? Helper { get; } = helper;
    internal string Summary { get; } = summary;
    internal AvailabilityProbeEndpoint? Probe { get; } = probe;
    internal string? Scope { get; } = scope;
    internal string? ProfileId { get; init; }
    internal bool UsesTunnel => Main.Tunnel || Helper?.Tunnel == true;
    internal string? ConnectionKey { get; set; }
    internal string? BindInterface { get; set; }

    internal bool Compatible(string? next) => Scope != null && Scope == next && Probe != null;

    // Avoid reverting a new route, trusted network, temporary exception, anonymous custom config or a change
    // of server/provider. The current policy must still match both before and after the attempted load.
    internal static string? Policy(Config live, CoreConfigContext context, CoreConfigContext? helper)
    {
        try
        {
            return ComputePolicy(live, context, helper);
        }
        catch (Exception ex)
        {
            // A snapshot is optional. If a preference changes during serialization, skip the fallback.
            Logging.SaveLog($"V2pn: recovery snapshot unavailable ({ex.GetType().Name})");
            return null;
        }
    }

    private static string? ComputePolicy(Config live, CoreConfigContext context, CoreConfigContext? helper)
    {
        var ui = live.UiItem;
        if (ui == null || live.IndexId.IsNullOrEmpty() || live.IndexId != context.Node.IndexId ||
            ui.V2pnTrustedLan != null || ui.V2pnTemporaryRoutes is { Count: > 0 } ||
            context.Node.ConfigType is EConfigType.Custom or EConfigType.PolicyGroup or EConfigType.ProxyChain ||
            context.FullConfigTemplate?.Enabled == true || helper?.FullConfigTemplate?.Enabled == true ||
            context.V2pnProviderRouting != null || context.V2pnTrafficFor(context.Node) != null ||
            !V2pnCorePreflight.Supported(context.RunCoreType) ||
            (helper != null && !V2pnCorePreflight.Supported(helper.RunCoreType)))
        {
            return null;
        }
        var relevant = new Config
        {
            IndexId = live.IndexId, CoreBasicItem = live.CoreBasicItem, Inbound = live.Inbound,
            RoutingBasicItem = live.RoutingBasicItem, TunModeItem = live.TunModeItem,
            SystemProxyItem = live.SystemProxyItem, SimpleDNSItem = live.SimpleDNSItem,
            V2pnKillSwitchItem = live.V2pnKillSwitchItem, V2pnBypassItem = live.V2pnBypassItem,
            CoreTypeItem = live.CoreTypeItem, ClashUIItem = live.ClashUIItem,
            UiItem = new UIItem
            {
                V2pnBlockAds = ui.V2pnBlockAds, V2pnSiteRules = ui.V2pnSiteRules,
                V2pnDirectApps = ui.V2pnDirectApps, V2pnProxyApps = ui.V2pnProxyApps,
            },
        };
        var parts = new[]
        {
            JsonUtils.Serialize(relevant, false),
            context.RoutingItem == null ? "-" : JsonUtils.Serialize(context.RoutingItem, false),
            context.RawDnsItem == null ? "-" : JsonUtils.Serialize(context.RawDnsItem, false),
            helper?.RoutingItem == null ? "-" : JsonUtils.Serialize(helper.RoutingItem, false),
            helper?.RawDnsItem == null ? "-" : JsonUtils.Serialize(helper.RawDnsItem, false),
        };
        if (parts.Any(string.IsNullOrEmpty))
        {
            return null;
        }
        string[] fields =
        [
            .. parts, context.RunCoreType.ToString(), helper?.RunCoreType.ToString() ?? "-",
            context.Node.ConfigType.ToString(), context.Node.Subid ?? "", context.Node.Address ?? "",
            context.Node.Port.ToString(), context.IsTunEnabled.ToString(), helper?.IsTunEnabled.ToString() ?? "-",
            context.AppConfig.CoreBasicItem?.BindInterface ?? "", V2pnNetworkId.Current ?? "",
        ];
        var key = JsonUtils.Serialize(fields, false);
        return string.IsNullOrEmpty(key) ? null : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
    }
}

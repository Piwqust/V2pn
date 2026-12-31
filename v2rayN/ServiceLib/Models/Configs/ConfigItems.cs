namespace ServiceLib.Models.Configs;

public class CoreBasicItem
{
    public bool LogEnabled { get; set; }

    public string Loglevel { get; set; }

    public string DefFingerprint { get; set; }

    public string DefUserAgent { get; set; }

    public string? SendThrough { get; set; }

    public string? BindInterface { get; set; }

    public bool EnableFragment { get; set; }

    public bool EnableFinalFragment { get; set; }

    public bool EnableCacheFile4Sbox { get; set; } = true;
}

public class InItem
{
    public int LocalPort { get; set; }
    public string Protocol { get; set; }
    public bool UdpEnabled { get; set; }
    public bool SniffingEnabled { get; set; } = true;
    public List<string>? DestOverride { get; set; } = ["http", "tls"];
    public bool RouteOnly { get; set; }
    public bool AllowLANConn { get; set; }
    public bool NewPort4LAN { get; set; }
    public string User { get; set; }
    public string Pass { get; set; }
    public bool SecondLocalPortEnabled { get; set; }
}

public class KcpItem
{
    public int Mtu { get; set; }

    public int Tti { get; set; }

    public int UplinkCapacity { get; set; }

    public int DownlinkCapacity { get; set; }

    public int CwndMultiplier { get; set; }

    public int MaxSendingWindow { get; set; }
}

public class GrpcItem
{
    public int? IdleTimeout { get; set; }
    public int? HealthCheckTimeout { get; set; }
    public bool? PermitWithoutStream { get; set; }
    public int? InitialWindowsSize { get; set; }
}

public class GUIItem
{
    public bool AutoRun { get; set; }
    public bool EnableStatistics { get; set; }
    public bool DisplayRealTimeSpeed { get; set; }
    public bool KeepOlderDedupl { get; set; }
    public int AutoUpdateInterval { get; set; }
    public bool EnableHWA { get; set; } = false;
    public bool EnableLog { get; set; } = true;
    public string? RootCertProvider { get; set; }
}

public class MsgUIItem
{
    public string? MainMsgFilter { get; set; }
    public bool? AutoRefresh { get; set; }
}

public partial class UIItem
{
    public bool EnableAutoAdjustMainLvColWidth { get; set; }
    public int MainGirdHeight1 { get; set; }
    public int MainGirdHeight2 { get; set; }
    public EGirdOrientation MainGirdOrientation { get; set; } = EGirdOrientation.Vertical;
    public string? ColorPrimaryName { get; set; }
    public string? CurrentTheme { get; set; }
    public string CurrentLanguage { get; set; }
    public string CurrentFontFamily { get; set; }
    public int CurrentFontSize { get; set; }
    public bool EnableDragDropSort { get; set; }
    public bool DoubleClick2Activate { get; set; }
    public bool AutoHideStartup { get; set; }
    public bool Hide2TrayWhenClose { get; set; }
    public bool MacOSShowInDock { get; set; }
    public List<ColumnItem> MainColumnItem { get; set; }
    public List<WindowSizeItem> WindowSizeItem { get; set; }
    public bool HideColumnIpInfo { get; set; }
    public int? FrozenColumnCount { get; set; }
}

public class ConstItem
{
    public string? SubConvertUrl { get; set; }
    public string? GeoSourceUrl { get; set; }
    public string? SrsSourceUrl { get; set; }
    public string? RouteRulesTemplateSourceUrl { get; set; }
}

public class KeyEventItem
{
    public EGlobalHotkey EGlobalHotkey { get; set; }

    public bool Alt { get; set; }

    public bool Control { get; set; }

    public bool Shift { get; set; }

    public int? KeyCode { get; set; }
}

public class CoreTypeItem
{
    public EConfigType ConfigType { get; set; }

    public ECoreType CoreType { get; set; }
}

public class TunModeItem
{
    public bool EnableTun { get; set; }
    public bool AutoRoute { get; set; } = true;
    public bool StrictRoute { get; set; } = true;
    public string Stack { get; set; }
    public int Mtu { get; set; }
    public bool EnableIPv6Address { get; set; }
    public string IcmpRouting { get; set; }
    public bool EnableLegacyProtect { get; set; } = true;
    public string? DnsMode { get; set; }
    public List<string>? RouteExcludeAddress { get; set; }
    public string IPv4Address { get; set; }
    public string IPv6Address { get; set; }
}

public class SpeedTestItem
{
    public int SpeedTestTimeout { get; set; }
    public string SpeedTestUrl { get; set; }
    public string SpeedPingTestUrl { get; set; }
    public int MixedConcurrencyCount { get; set; }
    public string IPAPIUrl { get; set; }
    public string UdpTestTarget { get; set; }
    public int? SpeedTestPageSize { get; set; }
    public int? SpeedTestDelayInterval { get; set; }
}

public class RoutingBasicItem
{
    public string DomainStrategy { get; set; }
    public string DomainStrategy4Singbox { get; set; }
    public string RoutingIndexId { get; set; }

    // V2pn: programs and sites that always go through one server or group, ahead of any rule set.
    public List<V2pnPin>? V2pnPins { get; set; }
}

public class ColumnItem
{
    public string Name { get; set; }
    public int Width { get; set; }
    public int Index { get; set; }
}

public class Mux4RayItem
{
    public int? Concurrency { get; set; }
    public int? XudpConcurrency { get; set; }
    public string? XudpProxyUDP443 { get; set; }
}

public class Mux4SboxItem
{
    public string Protocol { get; set; }
    public int MaxConnections { get; set; }
    public bool? Padding { get; set; }
}

public class HysteriaItem
{
    public int UpMbps { get; set; }
    public int DownMbps { get; set; }
    public int HopInterval { get; set; } = Global.Hysteria2DefaultHopInt;
}

public class ClashUIItem
{
    public bool EnableIPv6 { get; set; }
    public bool EnableMixinContent { get; set; }
    public int ProxiesSorting { get; set; }
    public bool ProxiesAutoRefresh { get; set; }
    public int ProxiesRefreshInterval { get; set; } = 2;
    public bool ConnectionsAutoRefresh { get; set; }
    public int ConnectionsRefreshInterval { get; set; } = 2;
    public List<ColumnItem> ConnectionsColumnItem { get; set; }
}

public class SystemProxyItem
{
    public ESysProxyType SysProxyType { get; set; }
    public string SystemProxyExceptions { get; set; }
    public bool NotProxyLocalAddress { get; set; } = true;
    public string SystemProxyAdvancedProtocol { get; set; }
    public string? CustomSystemProxyPacPath { get; set; }
    public string? CustomSystemProxyScriptPath { get; set; }
}

public class WebDavItem
{
    public string? Url { get; set; }
    public string? UserName { get; set; }
    public string? Password { get; set; }
    public string? DirName { get; set; }
}

public class CheckUpdateItem
{
    public bool UpdateViaProxy { get; set; } = true;
    public List<string>? SelectedCoreTypes { get; set; }
    public List<string>? CheckPreReleaseCoreTypes { get; set; }
}

public class Fragment4RayItem
{
    public string? Packets { get; set; }
    public List<string>? Lengths { get; set; }
    public List<string>? Delays { get; set; }
    public string? MaxSplit { get; set; }

    // For migration from old version, remove those properties in the future
    public string? Length { get; set; }

    public string? Interval { get; set; }
    // migration end
}

public class WindowSizeItem
{
    public string TypeName { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    // V2pn: where the main window was (physical pixels, normal bounds) and whether it was maximized.
    public int? X { get; set; }
    public int? Y { get; set; }
    public bool IsMaximized { get; set; }
}

public class SimpleDNSItem
{
    public bool? UseSystemHosts { get; set; }
    public bool? AddCommonHosts { get; set; }
    public bool? FakeIP { get; set; }
    public bool? GlobalFakeIp { get; set; }
    public string? FakeIPRange { get; set; }
    public bool? FakeIPv6 { get; set; }
    public string? FakeIPv6Range { get; set; }
    public bool? BlockBindingQuery { get; set; }
    public bool? BlockAAAAQuery { get; set; }
    public string? DirectDNS { get; set; }
    public string? RemoteDNS { get; set; }
    public string? BootstrapDNS { get; set; }
    public string? Strategy4Freedom { get; set; }
    public string? Strategy4Proxy { get; set; }
    public string? Strategy4ProxyDial { get; set; }
    public bool? ServeStale { get; set; }
    public bool? ParallelQuery { get; set; }
    public string? Hosts { get; set; }
    public string? DirectExpectedIPs { get; set; }
    public bool? EnableHappyEyeballs { get; set; }
}

public class HappyEyeballs4RayItem
{
    public int? TryDelayMs { get; set; }
    public bool? PrioritizeIPv6 { get; set; }
    public int? Interleave { get; set; }
    public int? MaxConcurrentTry { get; set; }
}

/// <summary>
/// V2pn: "Обход блокировок". Nothing here changes how V2pn connects until <see cref="Enabled"/> is on; the other
/// switches only matter under it.
/// </summary>
public class V2pnBypassItem
{
    public bool Enabled { get; set; }

    // Tests open few TLS handshakes at a time, cores get explicit multiplexing and a browser fingerprint.
    public bool CalmTests { get; set; } = true;

    // A server that stops answering gets the bypass ways tried on it, one by one, without asking.
    public bool AutoTune { get; set; } = true;

    // A way found for a server is kept for the network it was found on (home Wi-Fi, a phone's hotspot).
    public bool PerNetwork { get; set; } = true;

    // Sites that go direct get their TLS handshake split too, against slowdowns of sites inside Russia's filter.
    public bool DirectFragment { get; set; }

    public List<V2pnBypassLearned>? Learned { get; set; }
}

/// <summary>
/// V2pn: the kill switch. Off by default: when it is off, a connection that drops switches V2pn off and the internet
/// goes on directly, as before.
/// </summary>
public class V2pnKillSwitchItem
{
    public bool Enabled { get; set; }

    // Printers, a NAS and the router's page stay reachable while the block holds (VPN mode).
    public bool AllowLan { get; set; } = true;

    // Programs that only ever go out through V2pn (V2pnAppKillSwitch), by file name: "claude.exe".
    public bool AppsEnabled { get; set; }

    public List<string>? Apps { get; set; }
}

/// <summary>
/// V2pn: "Всегда на связи" (V2pnAlwaysOn). Off by default: a person who is at the computer may prefer to be asked before
/// the country changes.
/// </summary>
public class V2pnAlwaysOnItem
{
    public bool Enabled { get; set; }

    // The computer does not go to sleep by itself while the mode keeps a connection.
    public bool KeepAwake { get; set; } = true;

    // After a move to another country: back to the country the person chose, once it has answered for a while.
    public bool ReturnHome { get; set; } = true;

    // The server the person chose, with its country and subscription in case an update takes it away.
    public string? HomeId { get; set; }

    public string? HomeCountry { get; set; }

    public string? HomeSubId { get; set; }

    // The server V2pn put in its place; null while the person's own one is used.
    public string? StandInId { get; set; }

    // The same for programs and sites that are pinned to a server of their own (V2pnOwnRoutes).
    public List<V2pnRouteStandIn>? Routes { get; set; }

    // What happened since the mode was turned on: Unix seconds, moves to another server, seconds without a connection.
    public long Since { get; set; }

    public int Switches { get; set; }

    public long DownSeconds { get; set; }

    public long LastDown { get; set; }
}

/// <summary>The way that made one server work on one network.</summary>
public class V2pnBypassLearned
{
    public string Network { get; set; } = string.Empty;
    public string ServerId { get; set; } = string.Empty;
    public string Variant { get; set; } = string.Empty;

    // Unix seconds.
    public long At { get; set; }
}

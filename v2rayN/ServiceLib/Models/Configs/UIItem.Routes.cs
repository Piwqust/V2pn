namespace ServiceLib.Models.Configs;

public partial class UIItem
{
    // Null leaves the existing LAN listeners exactly as configured.
    public string? V2pnTrustedLan { get; set; }
    public List<V2pnRouteProfile>? V2pnRouteProfiles { get; set; }
    public List<V2pnTemporaryRoute>? V2pnTemporaryRoutes { get; set; }
    public List<V2pnAppRule>? V2pnProxyApps { get; set; }
}

namespace ServiceLib.Models.Configs;

public class Config
{
    #region property

    public string PreIndexId { get; set; }
    public string IndexId { get; set; }
    public string SubIndexId { get; set; }

    #endregion property

    #region other entities

    public CheckUpdateItem CheckUpdateItem { get; set; }
    public ClashUIItem ClashUIItem { get; set; }
    public ConstItem ConstItem { get; set; }
    public CoreBasicItem CoreBasicItem { get; set; }
    public Fragment4RayItem? Fragment4RayItem { get; set; }
    public GrpcItem GrpcItem { get; set; }
    public GUIItem GuiItem { get; set; }
    public HappyEyeballs4RayItem HappyEyeballs4RayItem { get; set; }
    public HysteriaItem HysteriaItem { get; set; }
    public KcpItem KcpItem { get; set; }
    public Mux4RayItem Mux4RayItem { get; set; }
    public Mux4SboxItem Mux4SboxItem { get; set; }
    public MsgUIItem MsgUIItem { get; set; }
    public RoutingBasicItem RoutingBasicItem { get; set; }
    public SimpleDNSItem SimpleDNSItem { get; set; }
    public SpeedTestItem SpeedTestItem { get; set; }
    public SystemProxyItem SystemProxyItem { get; set; }
    public TunModeItem TunModeItem { get; set; }
    public UIItem UiItem { get; set; }
    public WebDavItem WebDavItem { get; set; }
    public List<CoreTypeItem> CoreTypeItem { get; set; }
    public List<KeyEventItem> GlobalHotkeys { get; set; }
    public List<InItem> Inbound { get; set; }

    // V2pn: the separately switched bypass of Russian blocking (V2pnBypass).
    public V2pnBypassItem? V2pnBypassItem { get; set; }

    // V2pn: the kill switch (V2pnKillSwitch).
    public V2pnKillSwitchItem? V2pnKillSwitchItem { get; set; }

    // V2pn: the mode that never gives a connection up (V2pnAlwaysOn).
    public V2pnAlwaysOnItem? V2pnAlwaysOnItem { get; set; }

    #endregion other entities
}

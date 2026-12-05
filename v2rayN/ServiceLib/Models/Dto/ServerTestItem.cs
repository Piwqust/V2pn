namespace ServiceLib.Models.Dto;

public class ServerTestItem
{
    public string? IndexId { get; set; }
    public string? Address { get; set; }
    public int Port { get; set; }
    public EConfigType ConfigType { get; set; }
    public bool AllowTest { get; set; }
    public int QueueNum { get; set; }
    public ProfileItem Profile { get; set; }
    public ECoreType CoreType { get; set; }

    /// <summary>V2pn: what the run's pings take turns at under "Бережные подключения"; null otherwise.</summary>
    public V2pnCalmGate? V2pnCalm { get; set; }
}

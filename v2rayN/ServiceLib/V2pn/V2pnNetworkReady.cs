namespace ServiceLib;

/// <summary>
/// V2pn: whether the computer has a network a connection can use yet. After it wakes, its adapters come up one by one
/// (Wi-Fi first, then an address, a gateway, the tunnels of other programs), and "network address changed" arrives for
/// each. A core restarted at the first one meets a network that is not there yet, a check made then fails whatever the
/// server is, and V2pn took the server for dead (2026-12-09 11:40 and 2026-12-10 20:21: four address changes in 25 s,
/// a restart at the first, a replacement of the server at the last). So it waits for a route before it judges anything.
/// </summary>
public static class V2pnNetworkReady
{
    /// <summary>What the decision needs to know about one adapter.</summary>
    public readonly record struct Adapter(OperationalStatus Status, NetworkInterfaceType Type, bool HasGateway, bool HasAddress);

    /// <summary>An adapter that is up, is not a loopback or a tunnel, and has both an address and a gateway.</summary>
    public static bool HasRoute(IEnumerable<Adapter> adapters) =>
        adapters.Any(a => a.Status == OperationalStatus.Up
            && a.Type is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            && a.HasGateway && a.HasAddress);

    /// <summary>The adapters of this computer, read now.</summary>
    public static bool Now()
    {
        try
        {
            return HasRoute(NetworkInterface.GetAllNetworkInterfaces().Select(Describe));
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnNetworkReady), ex);
            return true; // unknown: do not hold the check back
        }
    }

    private static Adapter Describe(NetworkInterface adapter)
    {
        if (adapter.OperationalStatus != OperationalStatus.Up)
        {
            return new(adapter.OperationalStatus, adapter.NetworkInterfaceType, false, false);
        }
        var properties = adapter.GetIPProperties();
        var gateway = properties.GatewayAddresses.Any(g => g.Address is { } a
            && !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.IPv6Any));
        // An address that is not link-local: 169.254.x.x is what an adapter gives itself when nobody answered its DHCP.
        var address = properties.UnicastAddresses.Any(u => u.Address.AddressFamily switch
        {
            AddressFamily.InterNetwork => u.Address.GetAddressBytes() is not [169, 254, ..],
            AddressFamily.InterNetworkV6 => !u.Address.IsIPv6LinkLocal && !IPAddress.IsLoopback(u.Address),
            _ => false,
        });
        return new(adapter.OperationalStatus, adapter.NetworkInterfaceType, gateway, address);
    }

    /// <summary>
    /// Waits, at most <paramref name="limit"/>, until there is a route; polls every second. Returns how long it waited,
    /// or null when no route appeared (the caller then goes on anyway: the check will say what is the matter).
    /// </summary>
    public static async Task<TimeSpan?> WaitAsync(TimeSpan limit, Func<bool>? ready = null, TimeSpan? poll = null,
        CancellationToken cancellationToken = default)
    {
        ready ??= Now;
        var step = poll ?? TimeSpan.FromSeconds(1);
        var waited = Stopwatch.StartNew();
        while (!ready())
        {
            if (waited.Elapsed >= limit)
            {
                return null;
            }
            await Task.Delay(step, cancellationToken);
        }
        return waited.Elapsed;
    }
}

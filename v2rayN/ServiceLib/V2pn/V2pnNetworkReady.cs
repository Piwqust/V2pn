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
    public readonly record struct Adapter(OperationalStatus Status, NetworkInterfaceType Type, bool HasGateway, bool HasAddress,
        string? Name = null);

    /// <summary>Another adapter's route cannot carry traffic bound to a specific interface.</summary>
    public static bool HasRoute(IEnumerable<Adapter> adapters, string? bindInterface = null) =>
        adapters.Any(a => (string.IsNullOrEmpty(bindInterface) || string.Equals(a.Name, bindInterface, StringComparison.OrdinalIgnoreCase))
            && a.Status == OperationalStatus.Up
            && a.Type is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            && a.HasGateway && a.HasAddress);

    /// <summary>The adapters of this computer, read now.</summary>
    public static bool Now() => NowFor(null);

    internal static bool NowFor(string? bindInterface)
    {
        try
        {
            return HasRoute(NetworkInterface.GetAllNetworkInterfaces().Select(Describe), bindInterface);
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
        var gateways = properties.GatewayAddresses.Select(g => g.Address).ToArray();
        return new(adapter.OperationalStatus, adapter.NetworkInterfaceType, gateways.Length > 0,
            HasMatchingAddress(gateways, properties.UnicastAddresses.Select(u => u.Address)), adapter.Name);
    }

    // An IPv6 router can be link-local, but an IPv6 source address cannot be for an internet destination.
    // An IPv4 address from DHCP and an IPv6 router alone are not a usable pair.
    internal static bool HasMatchingAddress(IEnumerable<IPAddress> gateways, IEnumerable<IPAddress> addresses)
    {
        var families = gateways.Where(a => !IPAddress.IsLoopback(a) && !a.Equals(IPAddress.Any)
            && !a.Equals(IPAddress.None) && !a.Equals(IPAddress.IPv6Any)).Select(a => a.AddressFamily).ToHashSet();
        return addresses.Any(a => families.Contains(a.AddressFamily) && !IPAddress.IsLoopback(a) && (a.AddressFamily switch
        {
            AddressFamily.InterNetwork => !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.None) && a.GetAddressBytes() is not [169, 254, ..],
            AddressFamily.InterNetworkV6 => !a.IsIPv6LinkLocal && !a.Equals(IPAddress.IPv6Any),
            _ => false,
        }));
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
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (ready())
            {
                return waited.Elapsed;
            }
            var remaining = limit - waited.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                return null;
            }
            await Task.Delay(remaining < step ? remaining : step, cancellationToken);
        }
    }
}

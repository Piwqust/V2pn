namespace ServiceLib;

/// <summary>
/// V2pn: which adapters are up, for the log. "Network address changed" said nothing about what changed: 12 of them in
/// five minutes on 2026-12-09 could have been the Wi-Fi or the tunnel adapter of another program, and nothing in the
/// log told them apart. Names and kinds only, no addresses: the log is shared when something is reported.
/// </summary>
public static class V2pnNetworkSnapshot
{
    private static readonly object Gate = new();
    private static IReadOnlyList<string>? _last;

    /// <summary>The adapters that are up, now, one short text each: name, kind, and whether it has a gateway.</summary>
    public static IReadOnlyList<string> Take()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(a => a.OperationalStatus == OperationalStatus.Up && a.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .Select(Describe)
                .OrderBy(text => text, StringComparer.Ordinal)
                .ToList();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(V2pnNetworkSnapshot), ex);
            return [];
        }
    }

    private static string Describe(NetworkInterface adapter)
    {
        var gateway = false;
        try
        {
            gateway = adapter.GetIPProperties().GatewayAddresses.Any(g => g.Address is { } a
                && !a.Equals(IPAddress.Any) && !a.Equals(IPAddress.IPv6Any));
        }
        catch
        {
        }
        return $"{adapter.Name} ({adapter.NetworkInterfaceType}, {(gateway ? "gateway" : "no gateway")})";
    }

    /// <summary>What changed between two snapshots, as one line.</summary>
    public static string Diff(IReadOnlyList<string>? before, IReadOnlyList<string> after)
    {
        if (before == null)
        {
            return after.Count == 0 ? "adapters up: none" : "adapters up: " + string.Join("; ", after);
        }
        var appeared = after.Except(before, StringComparer.Ordinal).ToList();
        var gone = before.Except(after, StringComparer.Ordinal).ToList();
        if (appeared.Count == 0 && gone.Count == 0)
        {
            return "the adapters up are the same as before";
        }
        var parts = new List<string>();
        if (appeared.Count > 0)
        {
            parts.Add("now up: " + string.Join("; ", appeared));
        }
        if (gone.Count > 0)
        {
            parts.Add("no longer up: " + string.Join("; ", gone));
        }
        return string.Join(", ", parts);
    }

    /// <summary>Takes a snapshot, says what changed since the last one, and keeps it for the next.</summary>
    public static string Change()
    {
        var now = Take();
        lock (Gate)
        {
            var text = Diff(_last, now);
            _last = now;
            return text;
        }
    }
}

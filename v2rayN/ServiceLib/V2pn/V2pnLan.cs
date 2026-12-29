using YamlDotNet.RepresentationModel;

namespace ServiceLib;

public sealed record V2pnLanAdapter(string Name, IPAddress Address, int Prefix, string? Key);
public sealed record V2pnLanClient(string Address, int Connections, long? Sent, long? Received);

public static class V2pnLan
{
    // Restricted mode keeps the core on loopback. Only the desktop relay can expose it.
    public static string Listener(UIItem? ui) => ui?.V2pnTrustedLan == null ? "0.0.0.0" : Global.Loopback;
    public static int Port(InItem inbound) => inbound.LocalPort + (inbound.NewPort4LAN ? (int)EInboundProtocol.socks3 : 0);

    // Validate the final serialized file, after custom and partner overrides have run. A missing
    // listen address can default to a wildcard, so restricted sharing requires explicit loopback.
    internal static bool LoopbackOnly(string? text, ECoreType core)
    {
        static bool Local(string? value) => value is "127.0.0.1" or "::1" or "[::1]";
        if (string.IsNullOrWhiteSpace(text)) return false;
        try
        {
            if (core == ECoreType.mihomo)
            {
                var yaml = YamlUtils.FromYaml(text);
                if (yaml == null || yaml["allow-lan"].ToString() != "false" || !Local(yaml["bind-address"].ToString())) return false;
                return !yaml.Children.TryGetValue("listeners", out var listeners) ||
                    listeners is YamlSequenceNode all && all.Children.All(l => l is YamlMappingNode &&
                        Local(l["listen"].ToString()));
            }
            if (core is not (ECoreType.Xray or ECoreType.sing_box)) return false;
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            var arrays = root.EnumerateObject().Where(p => p.Name.Equals("inbounds", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (arrays.Length != 1 || arrays[0].Value.ValueKind != JsonValueKind.Array) return false;
            foreach (var inbound in arrays[0].Value.EnumerateArray())
            {
                var kinds = inbound.EnumerateObject().Where(p =>
                    p.Name.Equals(core == ECoreType.Xray ? "protocol" : "type", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (kinds.Length != 1) return false;
                if (kinds[0].Value.GetString() == "tun") continue;
                var addresses = inbound.EnumerateObject().Where(p => p.Name.Equals("listen", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (addresses.Length != 1 || !Local(addresses[0].Value.GetString())) return false;
            }
            return true;
        }
        catch (Exception) { return false; }
    }

    public static string? Fingerprint(string adapterId, IPAddress gateway, string? mac)
    {
        var address = V2pnNetworkId.NormalizeMac(mac);
        if (address.Length == 0 || !Private(gateway) || string.IsNullOrWhiteSpace(adapterId)) return null;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{adapterId}|{gateway}|{address}")));
    }

    private static bool Private(IPAddress ip) => ip.GetAddressBytes() is
        [10, _, _, _] or [172, >= 16 and <= 31, _, _] or [192, 168, _, _];

    public static bool Allows(V2pnLanAdapter adapter, string? trusted, IPAddress remote)
    {
        if (string.IsNullOrEmpty(trusted) || adapter.Key != trusted || adapter.Prefix is < 8 or > 30 ||
            !Private(adapter.Address) || !Private(remote) || remote.Equals(adapter.Address)) return false;
        var local = adapter.Address.GetAddressBytes();
        var other = remote.GetAddressBytes();
        for (int i = 0; i < 4; i++)
        {
            var bits = Math.Clamp(adapter.Prefix - i * 8, 0, 8);
            if (((local[i] ^ other[i]) >> (8 - bits)) != 0) return false;
        }
        return true;
    }

    public static List<V2pnLanAdapter> Adapters(bool identify)
    {
        var result = new List<V2pnLanAdapter>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            try
            {
                var props = nic.GetIPProperties();
                var gateway = props.GatewayAddresses.Select(g => g.Address).FirstOrDefault(Private);
                foreach (var ip in props.UnicastAddresses.Where(u => Private(u.Address)))
                {
                    string? key = null;
                    if (identify && OperatingSystem.IsWindows() && gateway != null && ip.PrefixLength is >= 8 and <= 30)
                    {
                        key = Fingerprint(nic.Id, gateway, V2pnNetworkId.WindowsArp(gateway, ip.Address));
                    }
                    result.Add(new(nic.Name, ip.Address, ip.PrefixLength, key));
                }
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException or SocketException)
            {
                // An unavailable adapter cannot be used to serve clients.
            }
        }
        return result;
    }

    public static List<V2pnLanClient> Clients(int port)
    {
        var network = IPGlobalProperties.GetIPGlobalProperties();
        var local = NetworkInterface.GetAllNetworkInterfaces().SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(unicast => unicast.Address.MapToIPv6()).ToHashSet();
        return network.GetActiveTcpConnections()
            .Where(c => c.State == TcpState.Established && c.LocalEndPoint.Port == port &&
                !IPAddress.IsLoopback(c.RemoteEndPoint.Address) && !local.Contains(c.RemoteEndPoint.Address.MapToIPv6()))
            .GroupBy(c => c.RemoteEndPoint.Address.ToString())
            .Select(g => new V2pnLanClient(g.Key, g.Count(), null, null)).ToList();
    }
}

/// <summary>Optional Windows-only relay. Accepts private same-subnet TCP on one explicitly chosen address.
/// The trusted identity is a hash of the interface, router IP and router MAC. A network change closes all
/// streams immediately. A missing identity, unverified loopback listener or bind failure keeps the port shut.
/// The core itself performs its normal SOCKS/HTTP authentication, even on a separate LAN port.</summary>
public sealed class V2pnLanRelay : IDisposable
{
    private readonly object _gate = new();
    private readonly SemaphoreSlim _slots = new(96);
    private Session? _active;
    private (V2pnLanAdapter Adapter, int Port, int Pid)? _bound;
    private bool _disposed;
    private int _generation;
    private int _refreshing;
    internal sealed class Counter
    {
        public int Connections;
        public long Sent;
        public long Received;
    }

    // A stalled adapter check must also stop established streams. Each listener owns its counters
    // so a late completion from the previous network can never modify the new session.
    internal sealed class Session : IDisposable
    {
        private readonly CancellationTokenSource _life = new();
        private readonly ConcurrentDictionary<string, Counter> _clients = new();
        private int _disposed;
        internal CancellationToken Token { get; }
        internal Session(TimeSpan timeout)
        {
            Token = _life.Token;
            Renew(timeout);
        }

        internal bool Renew(TimeSpan timeout)
        {
            if (Token.IsCancellationRequested) return false;
            _life.CancelAfter(timeout);
            return !Token.IsCancellationRequested;
        }

        internal Counter? Enter(string remote)
        {
            if (Token.IsCancellationRequested) return null;
            var counter = _clients.GetOrAdd(remote, static _ => new Counter());
            Interlocked.Increment(ref counter.Connections);
            return counter;
        }

        internal List<V2pnLanClient> Clients() => Token.IsCancellationRequested ? [] : _clients
            .Select(p => new V2pnLanClient(p.Key, Volatile.Read(ref p.Value.Connections),
                Interlocked.Read(ref p.Value.Sent), Interlocked.Read(ref p.Value.Received)))
            .Where(c => c.Connections > 0).ToList();

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _life.Cancel();
            _life.Dispose();
        }
    }

    private static readonly TimeSpan VerificationLifetime = TimeSpan.FromSeconds(12);
    public List<V2pnLanClient> Clients() { lock (_gate) return _active?.Clients() ?? []; }

    public string? Address { get { lock (_gate) return _active?.Token.IsCancellationRequested == false ? _bound?.Adapter.Address.ToString() : null; } }

    public void Start() => NetworkChange.NetworkAddressChanged += OnChange;

    private void OnChange(object? sender, EventArgs e) => Close();

    public void Close()
    {
        lock (_gate)
        {
            _generation++;
            _active?.Dispose();
            _active = null;
            _bound = null;
        }
    }

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnChange;
        lock (_gate)
        {
            _disposed = true;
            Close();
        }
    }

    public async Task RefreshAsync(Config config)
    {
        if (Interlocked.Exchange(ref _refreshing, 1) != 0) return;
        try
        {
            var generation = Volatile.Read(ref _generation);
            var inbound = config.Inbound.FirstOrDefault();
            if (!OperatingSystem.IsWindows() || inbound?.AllowLANConn != true ||
                config.UiItem.V2pnTrustedLan is not { Length: > 0 } key ||
                V2pnConnection.IsOff(config) || !CoreManager.Instance.IsConnectionAlive ||
                CoreManager.Instance.ActiveMainPid is not { } pid)
            {
                Close();
                return;
            }
            var port = V2pnLan.Port(inbound);
            var adapter = await Task.Run(() =>
                V2pnPortOwner.FindLoopbackPid(port) == pid ? V2pnLan.Adapters(true).FirstOrDefault(a => a.Key == key) : null);
            lock (_gate)
            {
                if (_disposed || generation != _generation) return;
                if (adapter == null || config.UiItem.V2pnTrustedLan != key || !inbound.AllowLANConn ||
                    config.Inbound.FirstOrDefault() != inbound || !CoreManager.Instance.IsConnectionAlive ||
                    CoreManager.Instance.ActiveMainPid != pid || V2pnLan.Port(inbound) != port || V2pnConnection.IsOff(config))
                {
                    Close();
                    return;
                }
                if (_bound == (adapter, port, pid) && _active?.Renew(VerificationLifetime) == true) return;
                Close();
                var listener = new TcpListener(adapter.Address, port) { ExclusiveAddressUse = true };
                try
                {
                    listener.Start(32);
                    _active = new Session(VerificationLifetime);
                    _bound = (adapter, port, pid);
                    _ = ListenAsync(listener, adapter, key, port, pid, _active);
                }
                catch
                {
                    listener.Dispose();
                    throw;
                }
            }
        }
        catch (Exception)
        {
            Close();
        }
        finally
        {
            Volatile.Write(ref _refreshing, 0);
        }
    }

    private async Task ListenAsync(TcpListener listener, V2pnLanAdapter adapter, string key, int port, int pid, Session session)
    {
        var token = session.Token;
        using (listener)
        using (token.Register(listener.Stop))
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    var incoming = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                    if (!token.IsCancellationRequested &&
                        incoming.Client.RemoteEndPoint is IPEndPoint remote &&
                        V2pnLan.Allows(adapter, key, remote.Address) && _slots.Wait(0))
                    {
                        _ = ServeAsync(incoming, remote.Address.ToString(), port, pid, session);
                    }
                    else incoming.Dispose();
                }
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            catch (Exception)
            {
                lock (_gate)
                {
                    if (!token.IsCancellationRequested) Close();
                }
            }
        }
    }

    private async Task ServeAsync(TcpClient incoming, string remote, int port, int pid, Session session)
    {
        var token = session.Token;
        Counter? counter = null;
        using (incoming)
        {
            try
            {
                if (token.IsCancellationRequested || CoreManager.Instance.ActiveMainPid != pid) return;
                using var backend = new TcpClient(AddressFamily.InterNetwork);
                using var streamLife = CancellationTokenSource.CreateLinkedTokenSource(token);
                await backend.ConnectAsync(IPAddress.Loopback, port, token).ConfigureAwait(false);
                // No data is forwarded until the process that owns the backend is confirmed after connect.
                if (token.IsCancellationRequested || CoreManager.Instance.ActiveMainPid != pid ||
                    V2pnPortOwner.FindLoopbackPid(port) != pid) return;
                counter = session.Enter(remote);
                if (counter == null) return;
                var up = PumpAsync(incoming, backend, counter, true, streamLife.Token);
                var down = PumpAsync(backend, incoming, counter, false, streamLife.Token);
                var first = await Task.WhenAny(up, down).ConfigureAwait(false);
                if (first.IsFaulted || first.IsCanceled) streamLife.Cancel();
                else streamLife.CancelAfter(TimeSpan.FromSeconds(30));
                await Task.WhenAll(up, down).ConfigureAwait(false);
            }
            catch (Exception) { /* Network transition, client closed, or the core stopped. */ }
            finally
            {
                if (counter != null) Interlocked.Decrement(ref counter.Connections);
                _slots.Release();
            }
        }
    }

    private static async Task PumpAsync(TcpClient source, TcpClient destination, Counter counter, bool up, CancellationToken token)
    {
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(32768);
        try
        {
            var from = source.GetStream();
            var to = destination.GetStream();
            while (await from.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false) is var length && length > 0)
            {
                await to.WriteAsync(buffer.AsMemory(0, length), token).ConfigureAwait(false);
                if (up) Interlocked.Add(ref counter.Sent, length);
                else Interlocked.Add(ref counter.Received, length);
            }
            destination.Client.Shutdown(SocketShutdown.Send);
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }
}

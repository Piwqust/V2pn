using YamlDotNet.RepresentationModel;

namespace ServiceLib;

public sealed record V2pnLanAdapter(string Name, IPAddress Address, int Prefix, string? Key);
public sealed record V2pnLanClient(string Address, int Connections, long? Sent, long? Received);

public static class V2pnLan
{
    /// <summary>Half a pair of credentials: a listener made from it would be open to everyone on the network.</summary>
    internal static bool HalfCredentials(InItem inbound) => inbound.User.IsNotEmpty() != inbound.Pass.IsNotEmpty();

    internal static string HalfCredentialsMessage => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
        ? "Для отдельного порта локальной сети заполните и логин, и пароль или очистите оба поля."
        : "The separate LAN port needs both a user and a password. Fill in both or clear both.";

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
    // A browser alone holds a hundred connections; the limit is against a flood, not for one phone and a laptop.
    private readonly SemaphoreSlim _slots = new(512);
    private Session? _active;
    private (V2pnLanAdapter Adapter, int Port, int Pid)? _bound;
    private bool _disposed;
    private int _generation;
    private int _refreshing;
    private string? _lastProblem;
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

    /// <summary>How long one direction may stay silent after the other side has finished sending.</summary>
    private static readonly TimeSpan HalfClosedIdle = TimeSpan.FromSeconds(30);

    // With a custom server that has a port of its own, the shared port belongs to the helper core.
    private static bool IsOurCore(int pid) =>
        CoreManager.Instance.ActiveMainPid == pid || CoreManager.Instance.ActiveHelperPid == pid;

    internal enum Verdict { Open, Wait, Close }

    /// <summary>
    /// What a check of the network says about the port. The router not answering once is no evidence of another network:
    /// the streams stay until their time runs out unless a check succeeds before that. Another router in its place is.
    /// </summary>
    internal static Verdict Judge(IReadOnlyList<V2pnLanAdapter>? adapters, string key, IPAddress? bound)
    {
        if (adapters == null)
        {
            return bound == null ? Verdict.Close : Verdict.Wait;
        }
        if (adapters.Any(a => a.Key == key))
        {
            return Verdict.Open;
        }
        return bound != null && adapters.FirstOrDefault(a => a.Address.Equals(bound)) is { Key: null } ? Verdict.Wait : Verdict.Close;
    }

    private void NoteProblem(string? problem)
    {
        if (problem != null && problem != _lastProblem)
        {
            Logging.SaveLog($"V2pn: the LAN port did not open ({problem})");
        }
        _lastProblem = problem;
    }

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
                V2pnConnection.IsOff(config) || !CoreManager.Instance.IsConnectionAlive)
            {
                Close();
                return;
            }
            var port = V2pnLan.Port(inbound);
            var (owner, adapters) = await Task.Run(() =>
            {
                var holder = V2pnPortOwner.FindLoopbackPid(port);
                return (holder, holder is { } p && IsOurCore(p) ? V2pnLan.Adapters(true) : null);
            });
            lock (_gate)
            {
                if (_disposed || generation != _generation) return;
                if (config.UiItem.V2pnTrustedLan != key || !inbound.AllowLANConn ||
                    config.Inbound.FirstOrDefault() != inbound || !CoreManager.Instance.IsConnectionAlive ||
                    V2pnLan.Port(inbound) != port || V2pnConnection.IsOff(config) ||
                    owner is { } found && !IsOurCore(found) || _bound is { } now && (now.Port != port || !IsOurCore(now.Pid)))
                {
                    Close();
                    return;
                }
                switch (Judge(owner == null ? null : adapters, key, _bound?.Adapter.Address))
                {
                    case Verdict.Wait:
                        return;
                    case Verdict.Close:
                        Close();
                        return;
                }
                var pid = owner!.Value;
                var adapter = adapters!.First(a => a.Key == key);
                if (_bound == (adapter, port, pid) && _active?.Renew(VerificationLifetime) == true) return;
                Close();
                var listener = new TcpListener(adapter.Address, port) { ExclusiveAddressUse = true };
                try
                {
                    listener.Start(32);
                    _active = new Session(VerificationLifetime);
                    _bound = (adapter, port, pid);
                    _ = ListenAsync(listener, adapter, key, port, pid, _active);
                    NoteProblem(null);
                }
                catch
                {
                    listener.Dispose();
                    throw;
                }
            }
        }
        catch (Exception ex)
        {
            // The port is taken on that address, or the adapter is going away. Tried again every few seconds, said once.
            NoteProblem(ex is SocketException socket ? socket.SocketErrorCode.ToString() : ex.GetType().Name);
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
                if (token.IsCancellationRequested || !IsOurCore(pid)) return;
                using var backend = new TcpClient(AddressFamily.InterNetwork);
                using var streamLife = CancellationTokenSource.CreateLinkedTokenSource(token);
                await backend.ConnectAsync(IPAddress.Loopback, port, token).ConfigureAwait(false);
                // No data is forwarded until the process that owns the backend is confirmed after connect.
                if (token.IsCancellationRequested || !IsOurCore(pid) ||
                    V2pnPortOwner.FindLoopbackPid(port) != pid) return;
                counter = session.Enter(remote);
                if (counter == null) return;
                // A client that has sent its request may close its side and go on downloading: the answer runs for as long
                // as it moves. Only a direction that went silent is cut.
                var halfClosed = 0;
                void Moved()
                {
                    if (Volatile.Read(ref halfClosed) == 1) streamLife.CancelAfter(HalfClosedIdle);
                }
                var up = PumpAsync(incoming, backend, counter, true, Moved, streamLife.Token);
                var down = PumpAsync(backend, incoming, counter, false, Moved, streamLife.Token);
                var first = await Task.WhenAny(up, down).ConfigureAwait(false);
                if (first.IsFaulted || first.IsCanceled) streamLife.Cancel();
                else
                {
                    Volatile.Write(ref halfClosed, 1);
                    streamLife.CancelAfter(HalfClosedIdle);
                }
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

    private static async Task PumpAsync(TcpClient source, TcpClient destination, Counter counter, bool up, Action moved,
        CancellationToken token)
    {
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(32768);
        try
        {
            var from = source.GetStream();
            var to = destination.GetStream();
            while (await from.ReadAsync(buffer.AsMemory(), token).ConfigureAwait(false) is var length && length > 0)
            {
                moved();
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

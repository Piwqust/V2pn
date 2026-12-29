extern alias AmazToolAssembly;

using System.Buffers.Binary;
using UpdateHealth = AmazToolAssembly::AmazTool.UpdateHealth;

namespace ServiceLib.Tests.V2pn;

public class UpdateHealthTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "synthetic-v2pn");
    private static readonly UpdateHealth.Snapshot Healthy = new(Path.Combine(Root, "V2pn.exe"), 10, 200,
        Path.Combine(Root, "bin", "xray", "xray.exe"), 11, 100, true, true);

    private static byte[] Listener(IPAddress ip, int pid, int port = 10808)
    {
        var v6 = ip.AddressFamily == AddressFamily.InterNetworkV6;
        var table = new byte[4 + (v6 ? 56 : 24)];
        BinaryPrimitives.WriteInt32LittleEndian(table, 1);
        var row = table.AsSpan(4);
        ip.GetAddressBytes().CopyTo(row[(v6 ? 0 : 4)..]);
        BinaryPrimitives.WriteUInt16BigEndian(row[(v6 ? 20 : 8)..], (ushort)port);
        BinaryPrimitives.WriteInt32LittleEndian(row[^4..], pid);
        return table;
    }

    [Test]
    public async Task UnderstandsDualStackAndRejectsSharedOrTruncatedTables()
    {
        var empty = new byte[4];
        var v6 = Listener(IPAddress.IPv6Any, 200);
        var local = Listener(IPAddress.Loopback, 200);
        var any = Listener(IPAddress.Any, 200);
        var foreign = Listener(IPAddress.Loopback, 300);

        await (UpdateHealth.FindListener(empty, v6, 10808) == (200, true)).Should().BeTrue();
        await (UpdateHealth.FindListener(local, empty, 10808) == (200, false)).Should().BeTrue();
        await (UpdateHealth.FindListener(any, empty, 10808) == (200, true)).Should().BeTrue();
        await (UpdateHealth.FindListener(local, v6, 10808) == (200, true)).Should().BeTrue();
        await (UpdateHealth.FindListener(foreign, v6, 10808) == null).Should().BeTrue();
        await (UpdateHealth.FindListener(local, v6[..^1], 10808) == null).Should().BeTrue();
        await (UpdateHealth.FindListener(any, v6, 10809) == null).Should().BeTrue();
        await (UpdateHealth.FindListener(empty, Listener(IPAddress.IPv6Loopback, 200), 10808) == null).Should().BeTrue();
    }

    [Test]
    public async Task WindowsProxyMustPointAtTheExpectedPort()
    {
        await UpdateHealth.ProxyPointsTo("127.0.0.1:10808", 10808).Should().BeTrue();
        await UpdateHealth.ProxyPointsTo("http=127.0.0.1:10808; https=127.0.0.1:10808", 10808).Should().BeTrue();
        foreach (var server in new[] { null, "", ";;", "127.0.0.1:108080", "proxy.invalid:10808", "127.0.0.1:10808@proxy.invalid",
                     "http=127.0.0.1:10808;https=127.0.0.1:10809" })
            await UpdateHealth.ProxyPointsTo(server, 10808).Should().BeFalse();
    }

    [Test]
    public async Task RejectsWrongOwnerAndLostLanBeforeAnyHttpRequest()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        bool Check(Func<UpdateHealth.Snapshot?> observe, string url = "http://probe.invalid/check") =>
            UpdateHealth.Probe(100, Root, port, true, true, url, TimeSpan.FromSeconds(1), observe);

        foreach (var state in new[] {
                     null, Healthy with { AppPath = Path.Combine(Root, "different.exe") },
                     Healthy with { ParentPid = 999 }, Healthy with { CoreStart = 9 },
                     Healthy with { CorePath = Path.Combine(Root, "bin-copy", "xray.exe") },
                     Healthy with { CorePath = Path.Combine(Root, "bin", "..", "xray.exe") },
                     Healthy with { Wildcard = false }, Healthy with { ProxyMatches = false } })
            await Check(() => state).Should().BeFalse();
        await Check(() => throw new UnauthorizedAccessException()).Should().BeFalse();
        await Check(() => Healthy, "ftp://probe.invalid/check").Should().BeFalse();
        await Check(() => Healthy, "https://test:secret@probe.invalid/check").Should().BeFalse();
        await listener.Pending().Should().BeFalse();
    }

    [Test]
    public async Task ChecksTheProxyAndRechecksWhoServedTheRequest()
    {
        var success = await ThroughFakeProxy(204, () => Healthy);
        await success.Healthy.Should().BeTrue();
        await success.Request.Should().BeEqualTo("GET http://probe.invalid/check HTTP/1.1");

        var local = await ThroughFakeProxy(200, () => Healthy with { Wildcard = false, ProxyMatches = false },
            lan: false, systemProxy: false);
        await local.Healthy.Should().BeTrue();

        var count = 0;
        var changed = await ThroughFakeProxy(204, () => ++count == 1 ? Healthy : Healthy with { CorePid = 201 });
        await changed.Healthy.Should().BeFalse();
        await count.Should().BeEqualTo(2);
    }

    [Test]
    public async Task DoesNotAcceptRedirectsProxyErrorsOrCaptivePortals()
    {
        var redirect = await ThroughFakeProxy(302, () => Healthy);
        var error = await ThroughFakeProxy(502, () => Healthy);
        await redirect.Healthy.Should().BeFalse();
        await error.Healthy.Should().BeFalse();
        var tunnel = await ThroughFakeProxy(502, () => Healthy, url: "https://probe.invalid/check");
        await tunnel.Request.Should().BeEqualTo("CONNECT probe.invalid:443 HTTP/1.1");
        await tunnel.Healthy.Should().BeFalse();
        var expected = new Uri("https://www.gstatic.com/generate_204");
        await UpdateHealth.ValidResponse(expected, HttpStatusCode.OK).Should().BeFalse();
        await UpdateHealth.ValidResponse(expected, HttpStatusCode.NoContent).Should().BeTrue();
        await UpdateHealth.ValidResponse(new Uri("http://probe.invalid/check"), HttpStatusCode.OK).Should().BeTrue();
    }

    [Test]
    public async Task TimesOutWhenTheListenerDoesNotAnswer()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var probe = Task.Run(() => UpdateHealth.Probe(100, Root, port, true, true, "http://probe.invalid/check",
            TimeSpan.FromMilliseconds(300), () => Healthy));
        var result = await probe.WaitAsync(TimeSpan.FromSeconds(5));
        await result.Should().BeFalse();
    }

    // No target DNS or outbound sockets: the listener answers the proxy request itself.
    private static async Task<(bool Healthy, string? Request)> ThroughFakeProxy(int status,
        Func<UpdateHealth.Snapshot?> observe, bool lan = true, bool systemProxy = true, string url = "http://probe.invalid/check")
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var token = deadline.Token;
        var probe = Task.Run(() => UpdateHealth.Probe(100, Root, port, lan, systemProxy, url,
            TimeSpan.FromSeconds(4), observe), token);
        using var client = await listener.AcceptTcpClientAsync(token);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        var firstLine = await reader.ReadLineAsync(token);
        while (await reader.ReadLineAsync(token) is { Length: > 0 }) { }
        await stream.WriteAsync(Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} Test\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), token);
        return (await probe.WaitAsync(token), firstLine);
    }
}

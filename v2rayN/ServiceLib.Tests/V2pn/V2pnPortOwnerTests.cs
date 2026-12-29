namespace ServiceLib.Tests.V2pn;

/// <summary>Who holds a local port: the log named no one, so V2pn's own slow-to-exit core passed for "another program".</summary>
public class V2pnPortOwnerTests
{
    // The port of a table row: the low 16 bits of a 32-bit field, in network byte order.
    private static byte[] PortField(int port) => [(byte)((port >> 8) & 0xFF), (byte)(port & 0xFF), 0, 0];

    private static byte[] Table4(params (string Address, int Port, int Pid)[] rows)
    {
        var bytes = new List<byte>(BitConverter.GetBytes(rows.Length));
        foreach (var (address, port, pid) in rows)
        {
            bytes.AddRange(BitConverter.GetBytes(2));                       // state: listening
            bytes.AddRange(IPAddress.Parse(address).GetAddressBytes());     // local address
            bytes.AddRange(PortField(port));                                // local port
            bytes.AddRange(new byte[8]);                                    // remote address and port
            bytes.AddRange(BitConverter.GetBytes(pid));                     // owner
        }
        return bytes.ToArray();
    }

    private static byte[] Table6(params (string Address, int Port, int Pid)[] rows)
    {
        var bytes = new List<byte>(BitConverter.GetBytes(rows.Length));
        foreach (var (address, port, pid) in rows)
        {
            bytes.AddRange(IPAddress.Parse(address).GetAddressBytes());     // local address (16)
            bytes.AddRange(new byte[4]);                                    // scope
            bytes.AddRange(PortField(port));                                // local port
            bytes.AddRange(new byte[16 + 4 + 4]);                           // remote address, scope, port
            bytes.AddRange(BitConverter.GetBytes(2));                       // state
            bytes.AddRange(BitConverter.GetBytes(pid));                     // owner
        }
        return bytes.ToArray();
    }

    [Test]
    public async Task APortInTheTable_GivesItsOwner()
    {
        var table = Table4(("0.0.0.0", 135, 900), ("127.0.0.1", 10808, 4242), ("127.0.0.1", 10812, 4242));

        await V2pnPortOwner.FindPid(table, false, 10808).Should().BeEqualTo(4242);
        await V2pnPortOwner.FindPid(table, false, 135).Should().BeEqualTo(900);
        await V2pnPortOwner.FindPid(table, false, 9999).Should().BeNull();
    }

    [Test]
    public async Task RestrictedLanChecksOnlyTheExactLoopbackBackendAndRejectsAmbiguousOwners()
    {
        const int port = 10808;
        var table = Table4(("192.168.1.9", port, 1), ("127.0.0.2", port, 2), ("127.0.0.1", port, 3));
        await V2pnPortOwner.FindPid(table, false, port, exactLoopback: true).Should().BeEqualTo(3);
        foreach (var invalid in new[]
        {
            Table4(("127.0.0.2", port, 3)), Table4(("0.0.0.0", port, 3)),
            Table4(("127.0.0.1", port, 3), ("0.0.0.0", port, 4)),
            Table4(("127.0.0.1", port, 3), ("127.0.0.1", port, 4)),
            table[..^1]
        })
            await V2pnPortOwner.FindPid(invalid, false, port, exactLoopback: true).Should().BeNull();
        await V2pnPortOwner.FindPid(Table6(("::1", port, 3)), true, port, exactLoopback: true).Should().BeNull();
    }

    [Test]
    public async Task AListenerOnOtherAddresses_IsNotWhatLocalTrafficReaches()
    {
        // A socket bound to the LAN address only does not answer on 127.0.0.1.
        var table = Table4(("192.168.1.5", 10808, 77));

        await V2pnPortOwner.FindPid(table, false, 10808).Should().BeNull();
    }

    [Test]
    public async Task TheDualStackListenerOfACore_IsFoundInTheV6Table()
    {
        // The core listens on "::" (Allow LAN): Windows lists it only in the IPv6 table.
        var table = Table6(("::", 10808, 31337));

        await V2pnPortOwner.FindPid(table, true, 10808).Should().BeEqualTo(31337);
    }

    [Test]
    public async Task ATruncatedOrEmptyTable_IsNotAnAnswer()
    {
        await V2pnPortOwner.FindPid([], false, 10808).Should().BeNull();
        var table = Table4(("127.0.0.1", 10808, 5));
        await V2pnPortOwner.FindPid(table[..^6], false, 10808).Should().BeNull();
    }

    [Test]
    public async Task APortFieldIsReadInNetworkOrder()
    {
        await V2pnPortOwner.NetworkPort(BitConverter.ToUInt32(PortField(10808))).Should().BeEqualTo(10808);
        await V2pnPortOwner.NetworkPort(BitConverter.ToUInt32(PortField(80))).Should().BeEqualTo(80);
        await V2pnPortOwner.NetworkPort(BitConverter.ToUInt32(PortField(65535))).Should().BeEqualTo(65535);
    }

    [Test]
    public async Task ThisProcess_IsFoundAsTheOwnerOfItsOwnListener()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var holder = V2pnPortOwner.Find(port);

            await holder.Should().NotBeNull();
            await holder!.Pid.Should().BeEqualTo(Environment.ProcessId);
            await holder.FilePath.Should().NotBeNull();
        }
        finally
        {
            listener.Stop();
        }
    }

    [Test]
    public async Task APortNobodyHolds_HasNoOwner()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await V2pnPortOwner.Find(port).Should().BeNull();
        await V2pnPortOwner.Find(0).Should().BeNull();
    }

    [Test]
    public async Task AProgramInsideTheBinFolder_IsOneOfV2pnsOwnCores()
    {
        var core = new V2pnPortHolder(10, @"C:\Users\x\AppData\Local\Programs\V2pn\bin\xray\xray.exe");

        await core.IsFrom(@"C:\Users\x\AppData\Local\Programs\V2pn\bin").Should().BeTrue();
        await core.IsFrom(@"C:\Users\x\AppData\Local\Programs\v2rayN\bin").Should().BeFalse();
        await new V2pnPortHolder(11, null).IsFrom(@"C:\bin").Should().BeFalse();
        await core.Describe().Should().Contain("xray.exe (pid 10");
    }
}

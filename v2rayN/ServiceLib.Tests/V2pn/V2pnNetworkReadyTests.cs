namespace ServiceLib.Tests.V2pn;

/// <summary>After a wake V2pn waits for a route before it judges the connection, and a caller waits for the check that follows.</summary>
public class V2pnNetworkReadyTests
{
    private static V2pnNetworkReady.Adapter A(OperationalStatus status = OperationalStatus.Up,
        NetworkInterfaceType type = NetworkInterfaceType.Wireless80211, bool gateway = true, bool address = true) =>
        new(status, type, gateway, address);

    [Test]
    public async Task AnAdapterThatIsUpWithAnAddressAndAGateway_IsARoute()
    {
        await V2pnNetworkReady.HasRoute([A()]).Should().BeTrue();
        await V2pnNetworkReady.HasRoute([A(type: NetworkInterfaceType.Ethernet)]).Should().BeTrue();
    }

    [Test]
    public async Task WithoutAnAddressOrAGatewayOrAnUpAdapter_ThereIsNoRoute()
    {
        // Wi-Fi associated, DHCP not answered yet: the adapter has no usable address.
        await V2pnNetworkReady.HasRoute([A(address: false)]).Should().BeFalse();
        await V2pnNetworkReady.HasRoute([A(gateway: false)]).Should().BeFalse();
        await V2pnNetworkReady.HasRoute([A(OperationalStatus.Down)]).Should().BeFalse();
        await V2pnNetworkReady.HasRoute([A(OperationalStatus.Dormant)]).Should().BeFalse();
        await V2pnNetworkReady.HasRoute([]).Should().BeFalse();
    }

    [Test]
    public async Task ALoopbackOrATunnelAdapter_IsNotTheNetwork()
    {
        await V2pnNetworkReady.HasRoute([A(type: NetworkInterfaceType.Loopback)]).Should().BeFalse();
        await V2pnNetworkReady.HasRoute([A(type: NetworkInterfaceType.Tunnel)]).Should().BeFalse();
        // ...but a real adapter beside them is.
        await V2pnNetworkReady.HasRoute([A(type: NetworkInterfaceType.Tunnel), A()]).Should().BeTrue();
    }

    [Test]
    public async Task ASecondNetworksGateway_DoesNotMakeTheBoundWifiReady()
    {
        var vpn = A(type: NetworkInterfaceType.Ethernet) with { Name = "TorrentVPN" };
        var wifi = A(address: false) with { Name = "Wi-Fi" };

        await V2pnNetworkReady.HasRoute([vpn, wifi]).Should().BeTrue();
        await V2pnNetworkReady.HasRoute([vpn], "Wi-Fi").Should().BeFalse();
        await V2pnNetworkReady.HasRoute([vpn, wifi], "Wi-Fi").Should().BeFalse();
        await V2pnNetworkReady.HasRoute([vpn, wifi with { HasAddress = true }], "wi-fi").Should().BeTrue();
    }

    [Test]
    public async Task ARouteNeedsAUsableSourceAddressOfTheGatewaysFamily()
    {
        var gateway4 = IPAddress.Parse("192.0.2.1");
        var gateway6 = IPAddress.Parse("fe80::1");
        var ip4 = IPAddress.Parse("192.0.2.10");
        var ip6 = IPAddress.Parse("2001:db8::10");

        await V2pnNetworkReady.HasMatchingAddress([gateway4], [ip6]).Should().BeFalse();
        await V2pnNetworkReady.HasMatchingAddress([gateway6], [ip4]).Should().BeFalse();
        await V2pnNetworkReady.HasMatchingAddress([gateway4, gateway6],
            [IPAddress.Any, IPAddress.IPv6Any, IPAddress.Loopback, IPAddress.IPv6Loopback,
                IPAddress.Parse("169.254.1.1"), IPAddress.Parse("fe80::2")]).Should().BeFalse();
        await V2pnNetworkReady.HasMatchingAddress([IPAddress.Any, IPAddress.IPv6Any], [ip4, ip6]).Should().BeFalse();
        await V2pnNetworkReady.HasMatchingAddress([gateway4], [ip4]).Should().BeTrue();
        await V2pnNetworkReady.HasMatchingAddress([gateway6], [ip6]).Should().BeTrue();
        await V2pnNetworkReady.HasMatchingAddress([gateway4, gateway6], [ip6]).Should().BeTrue();
    }

    [Test]
    public async Task TheWait_EndsAsSoonAsThereIsARoute()
    {
        var polls = 0;

        var waited = await V2pnNetworkReady.WaitAsync(TimeSpan.FromSeconds(30), () => ++polls >= 4, TimeSpan.FromMilliseconds(5));

        await waited.HasValue.Should().BeTrue();
        await polls.Should().BeEqualTo(4);
    }

    [Test]
    public async Task TheWait_GivesUpAtTheLimit_AndSaysSo()
    {
        var waited = await V2pnNetworkReady.WaitAsync(TimeSpan.FromMilliseconds(60), () => false, TimeSpan.FromMilliseconds(10));

        await waited.HasValue.Should().BeFalse();
    }

    [Test]
    public async Task ARouteThatIsThereAlready_CostsNoWait()
    {
        var waited = await V2pnNetworkReady.WaitAsync(TimeSpan.FromSeconds(30), () => true);

        await waited.HasValue.Should().BeTrue();
        await (waited!.Value < TimeSpan.FromMilliseconds(500)).Should().BeTrue();
    }

    [Test]
    public async Task ACallerAskingDuringACheck_GetsTheResultOfTheCheckThatFollows()
    {
        var waiters = new V2pnCheckWaiters<AvailabilityCheckResult>();

        var first = waiters.WaitAsync(TimeSpan.FromSeconds(10));
        var second = waiters.WaitAsync(TimeSpan.FromSeconds(10));
        waiters.Complete(new AvailabilityCheckResult(AvailabilityState.NoResponse));

        await (await first)!.State.Should().BeEqualTo(AvailabilityState.NoResponse);
        await (await second)!.State.Should().BeEqualTo(AvailabilityState.NoResponse);
    }

    [Test]
    public async Task ACheckThatNeverEnds_ReleasesTheWaiterAtTheLimit()
    {
        var waiters = new V2pnCheckWaiters<AvailabilityCheckResult>();

        var result = await waiters.WaitAsync(TimeSpan.FromMilliseconds(40));

        await result.Should().BeNull();
    }

    [Test]
    public async Task ACheckWithNobodyWaiting_ChangesNothing()
    {
        var waiters = new V2pnCheckWaiters<AvailabilityCheckResult>();

        waiters.Complete(new AvailabilityCheckResult(AvailabilityState.Available, 10));
        var later = waiters.WaitAsync(TimeSpan.FromMilliseconds(40));

        // The earlier result is not handed to a caller that asked afterwards.
        await (await later).Should().BeNull();
    }
}

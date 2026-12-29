namespace ServiceLib.Tests.V2pn;

public class V2pnPreflightHoldTests
{
    private static Config ConfigFor(bool tun = false, bool enabled = true) => new()
    {
        TunModeItem = new() { EnableTun = tun },
        SystemProxyItem = new() { SysProxyType = tun ? ESysProxyType.ForcedClear : ESysProxyType.ForcedChange },
        V2pnKillSwitchItem = new() { Enabled = enabled }
    };

    private sealed class Harness
    {
        public List<string> Calls { get; } = [];
        public bool Current = true;
        public bool Firewall = true;
        public bool Free = true;
        public bool CancelOnCheck;
        public bool Applied = true;

        public Task<V2pnKillSwitch.FailureAction> Run(Config config, EV2pnFailureCause cause = EV2pnFailureCause.Unknown)
            => V2pnKillSwitch.StopFailedAsync(config, cause, () => Current,
                () => { Calls.Add("sync"); return Firewall; },
                () => { Calls.Add("stop"); return Task.CompletedTask; },
                () => { Calls.Add("check"); if (CancelOnCheck) Current = false; return Task.FromResult(Free); },
                () => { Calls.Add("proxy"); return Task.FromResult(Applied); });

        public string Order => string.Join("-", Calls);
    }

    [Test]
    public async Task TunnelSyncPrecedesStopAndOnlyAnActiveBlockCounts()
    {
        foreach (var active in new[] { true, false })
        {
            var h = new Harness { Firewall = active };
            var result = await h.Run(ConfigFor(tun: true));
            await h.Order.Should().BeEqualTo("sync-stop");
            await result.Should().BeEqualTo(active ? V2pnKillSwitch.FailureAction.Holding : V2pnKillSwitch.FailureAction.Off);
        }
    }

    [Test]
    public async Task DisabledOrDisconnectedDoesNotTouchFirewallOrProxy()
    {
        var disconnected = ConfigFor();
        disconnected.SystemProxyItem.SysProxyType = ESysProxyType.ForcedClear;
        foreach (var c in new[] { ConfigFor(true, false), ConfigFor(false, false), disconnected })
        {
            var h = new Harness();
            await (await h.Run(c)).Should().BeEqualTo(V2pnKillSwitch.FailureAction.Off);
            await h.Order.Should().BeEqualTo("stop");
        }
    }

    [Test]
    public async Task MissingExecutableAndOccupiedPortNeverRedirectToAnotherProgram()
    {
        var h = new Harness { Free = false };
        await (await h.Run(ConfigFor())).Should().BeEqualTo(V2pnKillSwitch.FailureAction.PortBusy);
        await h.Order.Should().BeEqualTo("stop-check");
        var alreadyBusy = new Harness();
        await (await alreadyBusy.Run(ConfigFor(), EV2pnFailureCause.PortBusy)).Should().BeEqualTo(V2pnKillSwitch.FailureAction.PortBusy);
        await alreadyBusy.Order.Should().BeEqualTo("stop");
    }

    [Test]
    public async Task FreePortIsCheckedAfterStopAndBeforeProxyChange()
    {
        var h = new Harness();
        await (await h.Run(ConfigFor())).Should().BeEqualTo(V2pnKillSwitch.FailureAction.Holding);
        await h.Order.Should().BeEqualTo("stop-check-proxy");
        var canceled = new Harness { CancelOnCheck = true };
        await (await canceled.Run(ConfigFor())).Should().BeEqualTo(V2pnKillSwitch.FailureAction.Superseded);
        await canceled.Order.Should().BeEqualTo("stop-check");
        var failed = new Harness { Applied = false };
        await (await failed.Run(ConfigFor())).Should().BeEqualTo(V2pnKillSwitch.FailureAction.Off);
    }

    [Test]
    public async Task UnknownProxyDestinationIsNotAssumedToBeHeld()
    {
        var advanced = ConfigFor();
        advanced.SystemProxyItem.SystemProxyAdvancedProtocol = "http=example.invalid:8080";
        var keep = ConfigFor();
        keep.SystemProxyItem.SysProxyType = ESysProxyType.Unchanged;
        var pac = ConfigFor();
        pac.SystemProxyItem.SysProxyType = ESysProxyType.Pac;
        foreach (var config in new[] { advanced, keep, pac })
        {
            var h = new Harness();
            await (await h.Run(config)).Should().BeEqualTo(V2pnKillSwitch.FailureAction.Off);
            await h.Order.Should().BeEqualTo("stop");
        }
    }
}

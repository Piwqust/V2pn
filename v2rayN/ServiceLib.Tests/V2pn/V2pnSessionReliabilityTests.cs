namespace ServiceLib.Tests.V2pn;

public class V2pnSessionReliabilityTests
{
    [Test]
    public async Task PrefixLookalikesAndTraversalAreNeverOwned()
    {
        const string root = @"C:\v2pn\bin";
        await new V2pnPortHolder(7, root + @"-other\xray.exe").IsFrom(root).Should().BeFalse();
        await new V2pnPortHolder(7, root + @"\..\elsewhere\xray.exe").IsFrom(root).Should().BeFalse();
        await new V2pnPortHolder(7, root + @"\xray\xray.exe").IsFrom(root + @"\").Should().BeTrue();
        await V2pnPortOwner.TryStopOwn(0, 0, root, null).Should().BeFalse();
    }

    [Test]
    public async Task AStopTimeoutIsProbedAgainBeforeFailing()
    {
        var occupied = true;
        var result = await V2pnPortWait.WaitFreeAsync(1234, "/v/bin", _ => occupied,
            _ => new(5, "/v/bin/xray/xray"), _ => { occupied = false; return false; },
            _ => Task.CompletedTask, tries: 1);

        await result.Free.Should().BeTrue();
        await result.StoppedOwnCore.Should().BeFalse();
    }

    [Test]
    public async Task AClientTakingOverThePortIsReportedAndNeverStopped()
    {
        var owner = new V2pnPortHolder(5, "/v/bin/xray/xray");
        var attempts = new List<int>();
        var result = await V2pnPortWait.WaitFreeAsync(1234, "/v/bin", _ => true, _ => owner, pid =>
        {
            attempts.Add(pid);
            owner = new(6, "/another/program");
            return true;
        }, _ => Task.CompletedTask, tries: 1);

        await result.Free.Should().BeFalse();
        await result.Holder!.Pid.Should().BeEqualTo(6);
        await attempts.Count.Should().BeEqualTo(1);
        await attempts[0].Should().BeEqualTo(5);
    }

    [Test]
    public async Task AWakeAfterAnAdapterEventSharesThatCheck()
    {
        var now = DateTime.UtcNow;
        await V2pnNetworkWatch.WakeAlreadySignalled(now, TimeSpan.FromMinutes(90), now.AddSeconds(-13)).Should().BeTrue();
        await V2pnNetworkWatch.WakeAlreadySignalled(now, TimeSpan.FromMinutes(90), now.AddMinutes(-90)).Should().BeFalse();
        await V2pnNetworkWatch.WakeAlreadySignalled(now, TimeSpan.FromSeconds(34), now.AddSeconds(-8)).Should().BeFalse();
        await V2pnNetworkWatch.WakeAlreadySignalled(now, TimeSpan.FromSeconds(34), now.AddSeconds(1)).Should().BeFalse();
    }

    [Test]
    public async Task FailedSearchAndAutomaticSwitchingOffStillAllowProbes()
    {
        var bad = new AvailabilityCheckResult(AvailabilityState.NoResponse);
        var now = DateTime.UtcNow;
        var tracker = new V2pnAutoSwitch();
        tracker.Searched(now);
        await tracker.OnResult(false, true, "one", bad, now).Should().BeEqualTo(EV2pnAutoAction.None);
        await V2pnAutoSwitch.CanRecheck(bad).Should().BeTrue();
        await V2pnAutoSwitch.CanRecheck(new(AvailabilityState.Available)).Should().BeTrue();
        await V2pnAutoSwitch.CanRecheck(new(AvailabilityState.Unsupported)).Should().BeFalse();
        await V2pnAutoSwitch.CanRecheck(new(AvailabilityState.Checking)).Should().BeFalse();
        await V2pnAutoSwitch.CanRecheck(AvailabilityCheckResult.Unchecked).Should().BeFalse();
        await V2pnAutoSwitch.NextCheck(1).Should().BeEqualTo(TimeSpan.FromSeconds(30));
        await V2pnAutoSwitch.NextCheck(2).Should().BeEqualTo(TimeSpan.FromMinutes(1));
        await V2pnAutoSwitch.NextCheck(3).Should().BeEqualTo(TimeSpan.FromMinutes(2));
        await V2pnAutoSwitch.NextCheck(4).Should().BeEqualTo(TimeSpan.FromMinutes(5));
        await V2pnAutoSwitch.NextCheck(0).Should().BeEqualTo(TimeSpan.FromMinutes(5));
    }

    [Test]
    public async Task PreflightNeverUsesTheLaunchCommand()
    {
        const string path = "folder with spaces/file.json";
        var args = V2pnCorePreflight.Arguments(ECoreType.Xray, path, "assets");
        await args[1].Should().BeEqualTo("-test");
        await args[^1].Should().BeEqualTo(path);
        await V2pnCorePreflight.Arguments(ECoreType.sing_box, path, "assets")[0].Should().BeEqualTo("check");
        await V2pnCorePreflight.Arguments(ECoreType.mihomo, path, "assets")[0].Should().BeEqualTo("-t");
        await V2pnCorePreflight.Arguments(ECoreType.mihomo, null, "assets")[0].Should().BeEqualTo("-v");
        await V2pnCorePreflight.Arguments(ECoreType.v2rayN, null, "assets").Length.Should().BeEqualTo(0);
        await V2pnCorePreflight.Matches(ECoreType.sing_box, "sing-box version 1.14.12").Should().BeTrue();
        await V2pnCorePreflight.Matches(ECoreType.sing_box, "Xray 26.12.22").Should().BeFalse();
        await V2pnCorePreflight.Matches(ECoreType.Xray, "Xray 26.12.22").Should().BeTrue();
        await V2pnCorePreflight.Matches(ECoreType.mihomo, "Mihomo Meta v1").Should().BeTrue();
    }

    [Test]
    public async Task PreflightRejectsMissingFilesAndCancellation()
    {
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        await (await V2pnCorePreflight.CheckAsync(ECoreType.Xray, "", missing)).Accepted.Should().BeFalse();
        await (await V2pnCorePreflight.CheckVersionAsync(ECoreType.Xray, missing)).Should().BeFalse();
        await (await V2pnCorePreflight.CheckVersionAsync(ECoreType.Xray, Environment.ProcessPath!, new(true))).Should().BeFalse();
    }

    private static CoreConfigContext Example() => new()
    {
        AppConfig = new Config
        {
            IndexId = "one",
            UiItem = new(),
            CoreBasicItem = new(),
            Inbound = [new() { LocalPort = 1234, AllowLANConn = true }],
            SystemProxyItem = new(),
            TunModeItem = new(),
            V2pnKillSwitchItem = new(),
        },
        RoutingItem = new() { Id = "standard", RuleSet = "[]" },
        Node = new() { IndexId = "one", Address = "example.invalid", Port = 443, ConfigType = EConfigType.VLESS },
        RunCoreType = ECoreType.Xray,
    };

    [Test]
    public async Task RollbackRequiresTheSameProfileRouteListenerAndProtection()
    {
        var main = Example();
        var config = main.AppConfig;
        string? Key() => V2pnPreparedConnection.Policy(config, main, null);
        var key = Key();
        await key.Should().NotBeNull();
        var plan = new V2pnPreparedConnection(new(ECoreType.Xray, false, false, 443, []),
            null, "", new(8080, "test"), key);
        await plan.Compatible(Key()).Should().BeTrue();
        config.IndexId = "two";
        await plan.Compatible(Key()).Should().BeFalse();
        config.IndexId = "one";
        config.Inbound[0].AllowLANConn = false;
        await plan.Compatible(Key()).Should().BeFalse();
        config.Inbound[0].AllowLANConn = true;
        config.Inbound[0].LocalPort++;
        await plan.Compatible(Key()).Should().BeFalse();
        config.Inbound[0].LocalPort--;
        config.V2pnKillSwitchItem!.Enabled = true;
        await plan.Compatible(Key()).Should().BeFalse();
        config.V2pnKillSwitchItem.Enabled = false;
        config.TunModeItem.EnableTun = true;
        await plan.Compatible(Key()).Should().BeFalse();
        config.TunModeItem.EnableTun = false;
        await plan.Compatible(Key()).Should().BeTrue();
        main.RoutingItem!.RuleSet = "changed";
        await plan.Compatible(Key()).Should().BeFalse();
    }

    [Test]
    public async Task TemporaryExceptionsAndLanRestrictionsAreNeverRestoredFromAnOldConfig()
    {
        var main = Example();
        var config = main.AppConfig;
        config.UiItem.V2pnTrustedLan = "home";
        await V2pnPreparedConnection.Policy(config, main, null).Should().BeNull();
        config.UiItem.V2pnTrustedLan = null;
        config.UiItem.V2pnTemporaryRoutes = [new() { Target = "example.invalid", Direct = true }];
        await V2pnPreparedConnection.Policy(config, main, null).Should().BeNull();
        config.UiItem.V2pnTemporaryRoutes.Clear();
        main.Node.ConfigType = EConfigType.Custom;
        await V2pnPreparedConnection.Policy(config, main, null).Should().BeNull();
    }
}

using ServiceLib.Tests.CoreConfig;
using YamlDotNet.RepresentationModel;

namespace ServiceLib.Tests.V2pn;

public class V2pnRoutePlanTests
{
    private sealed class RestoreConfig : IDisposable
    {
        private readonly Config _before = ConfigState.Instance.Current;
        public void Dispose() => ConfigState.Instance.SetCurrent(_before);
    }

    private static RoutingItem Preset(UIItem ui) => new()
    {
        Id = "v2pn-all",
        RuleSet = JsonUtils.Serialize(V2pnPresetRules.Rules(EV2pnPreset.All, ui.V2pnBlockAds,
            ui.V2pnSiteRules, ui.V2pnDirectApps), false)
    };

    [Test]
    public async Task TemporaryOverrideNeverReplacesPermanentRuleAndExpiresAcrossRestarts()
    {
        var ui = new UIItem();
        await V2pnRoutePlan.Set(ui, "https://EXAMPLE.com/path?token=redacted", false, false, 10, 0).Should().BeTrue();
        await V2pnRoutePlan.Set(ui, "example.com", false, true, 10, 30).Should().BeTrue();
        var original = Preset(ui);
        var config = V2pnRoutePlan.Effective(original, ui, 1809);
        var rules = JsonUtils.Deserialize<List<RulesItem>>(config!.RuleSet)!;
        await rules[0].OutboundTag.Should().BeEqualTo(Global.DirectTag);
        await rules[1].OutboundTag.Should().BeEqualTo(Global.ProxyTag);
        await rules[0].Domain!.Single().Should().BeEqualTo("domain:example.com");
        await ui.V2pnSiteRules!.Single().Direct.Should().BeFalse();
        var reopened = JsonUtils.Deserialize<UIItem>(JsonUtils.Serialize(ui, false))!;
        await V2pnRoutePlan.Effective(original, reopened, 1810)!.RuleSet.Should().BeEqualTo(original.RuleSet);
        await V2pnRoutePlan.Expire(reopened, 1810).Should().BeTrue();
        await V2pnRoutePlan.Expire(reopened, 1810).Should().BeFalse();
        await reopened.V2pnTemporaryRoutes!.Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task ExpirationDoesNotReconnectForStartupDebrisOrIneffectiveRules()
    {
        var ui = new UIItem
        {
            V2pnTemporaryRoutes = [null!, new() { Target = null!, Until = 80 },
                new() { Target = "broken.invalid", Until = long.MaxValue },
                new() { Target = "old.invalid", Until = 90 },
                new() { Target = "agent.exe", Program = true, Until = 110 },
                new() { Target = "one.invalid", Until = 120 },
                new() { Target = "two.invalid", Until = 140 }]
        };
        await V2pnRoutePlan.Active(ui, 110).Count().Should().BeEqualTo(2);
        await V2pnRoutePlan.Expire(ui, 110, out var first).Should().BeTrue();
        await V2pnRoutePlan.NeedsReload(first, 100, false, false).Should().BeFalse();
        await V2pnRoutePlan.NeedsReload(first, 100, true, true).Should().BeTrue();
        await V2pnRoutePlan.Expire(ui, 120, out var second).Should().BeTrue();
        await V2pnRoutePlan.NeedsReload(second, 100, true, true).Should().BeFalse();
        await V2pnRoutePlan.NeedsReload(second, 100, false, false).Should().BeTrue();
        await ui.V2pnTemporaryRoutes!.Single().Target.Should().BeEqualTo("two.invalid");
        await V2pnRoutePlan.Expire(ui, 120).Should().BeFalse();
    }

    [Test]
    [NotInParallel]
    public async Task GeneratedXrayProviderRulesOverrideSitesButKeepTimedTunProgramsUntilExpiry()
    {
        using var restore = new RestoreConfig();
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray);
        var ui = config.UiItem;
        V2pnRoutePlan.Set(ui, "ignored.invalid", false, true, 10, 1);
        V2pnRoutePlan.Set(ui, "TimedApp.exe", true, true, 10, 1);
        var provider = V2pnProviderRouting.Parse(
            """{"rules":[{"domain":["domain:provider.invalid"],"outboundTag":"proxy"}]}""", (_, _) => true);
        string Generate(bool tun, long now)
        {
            var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.Xray) with
            {
                RoutingItem = V2pnRoutePlan.Effective(Preset(ui), ui, now),
                IsTunEnabled = tun,
                V2pnProviderRouting = provider
            };
            var text = new CoreConfigV2rayService(context).GenerateClientConfigContent().Data!.ToString()!;
            return JsonNode.Parse(text)!["routing"]!["rules"]!.ToJsonString();
        }
        var active = Generate(true, 69);
        await active.Should().Contain("provider.invalid");
        await active.Should().Contain("TimedApp.exe");
        await active.Should().NotContain("ignored.invalid");
        await Generate(false, 69).Should().NotContain("TimedApp.exe");
        await Generate(true, 70).Should().NotContain("TimedApp.exe");
        var preview = V2pnRoutePlan.Explain(ui, "custom", true, true, "ignored.invalid", null, [], 69);
        await preview.Source.Should().BeEqualTo(EV2pnRouteSource.Provider);
    }

    [Test]
    public async Task TimedProgramsOverrideBypassInTunnelOnlyBeforeTemporarySites()
    {
        var ui = new UIItem();
        V2pnRoutePlan.Set(ui, "Agent.exe", true, true, 10, 0);
        V2pnRoutePlan.Set(ui, "example.org", false, true, 10, 30);
        V2pnRoutePlan.Set(ui, "Agent.exe", true, false, 10, 30);
        var actual = V2pnRoutePlan.Effective(Preset(ui), ui, 100)!;
        var rules = JsonUtils.Deserialize<List<RulesItem>>(actual.RuleSet)!;
        await V2pnPresetRules.IsAppRule(rules[0]).Should().BeTrue();
        await rules[0].OutboundTag.Should().BeEqualTo(Global.ProxyTag);
        await V2pnPresetRules.IsAppRule(rules[1]).Should().BeTrue();
        await rules[1].OutboundTag.Should().BeEqualTo(Global.DirectTag);
        await rules[2].Domain!.Single().Should().BeEqualTo("domain:example.org");
        var app = V2pnRoutePlan.Explain(ui, actual.Id, true, false, "example.org", "AGENT.EXE", [], 100);
        var site = V2pnRoutePlan.Explain(ui, actual.Id, false, false, "a.example.org", "Agent.exe", [], 100);
        await app.Source.Should().BeEqualTo(EV2pnRouteSource.TemporaryProgram);
        await site.Source.Should().BeEqualTo(EV2pnRouteSource.TemporarySite);
    }

    [Test]
    public async Task ManualEditReplacesTimerAndOtherDirectionForSameProgram()
    {
        var ui = new UIItem();
        V2pnRoutePlan.Set(ui, "Agent.exe", true, true, 10, 0);
        V2pnRoutePlan.Set(ui, "agent.EXE", true, true, 10, 30);
        V2pnRoutePlan.Set(ui, "Agent.exe", true, false, 10, 0);
        await ui.V2pnDirectApps!.Count.Should().BeEqualTo(0);
        await ui.V2pnProxyApps!.Single().Process.Should().BeEqualTo("Agent.exe");
        await ui.V2pnTemporaryRoutes!.Count.Should().BeEqualTo(0);
        var rules = JsonUtils.Deserialize<List<RulesItem>>(V2pnRoutePlan.Effective(Preset(ui), ui, 15)!.RuleSet)!;
        await rules[0].OutboundTag.Should().BeEqualTo(Global.ProxyTag);
        await V2pnPresetRules.IsAppRule(rules[0]).Should().BeTrue();
    }

    [Test]
    public async Task PinsProviderAndExactDomainKeepTheirPriority()
    {
        var ui = new UIItem { V2pnSiteRules = [new() { Domain = "example.com", Direct = true, Subdomains = false }] };
        List<V2pnPin> pins = [new() { Id = "pin", Name = "Work", ServerId = "id", Sites = ["example.com"] }];
        var pinned = V2pnRoutePlan.Explain(ui, "v2pn-all", true, false, "a.example.com", null, pins, 10);
        var child = V2pnRoutePlan.Explain(ui, "v2pn-all", true, false, "a.example.com", null, [], 10);
        var similar = V2pnRoutePlan.Explain(ui, "v2pn-all", true, false, "notexample.com", null, pins, 10);
        var exact = V2pnRoutePlan.Explain(ui, "v2pn-all", true, false, "example.com", null, [], 10);
        var provider = V2pnRoutePlan.Explain(ui, "v2pn-all", true, true, "example.com", null, [], 10);
        await pinned.Source.Should().BeEqualTo(EV2pnRouteSource.Pin);
        await child.Source.Should().BeEqualTo(EV2pnRouteSource.Preset);
        await similar.Source.Should().BeEqualTo(EV2pnRouteSource.Preset);
        await exact.Source.Should().BeEqualTo(EV2pnRouteSource.Site);
        await provider.Source.Should().BeEqualTo(EV2pnRouteSource.Provider);
    }

    [Test]
    public async Task ProfilesAreIndependentAndExcludeLanAndTemporaryRules()
    {
        var ui = new UIItem { V2pnTrustedLan = "key", V2pnBlockAds = true };
        V2pnRoutePlan.Set(ui, "test.invalid", false, true, 1, 0);
        var profile = V2pnRoutePlan.Snapshot(ui, "v2pn-all", "Work");
        ui.V2pnSiteRules!.Single().Direct = false;
        ui.V2pnTrustedLan = "new";
        ui.V2pnBlockAds = false;
        V2pnRoutePlan.Set(ui, "agent.exe", true, false, 10, 30);
        V2pnRoutePlan.Restore(ui, profile);
        await ui.V2pnTrustedLan.Should().BeEqualTo("new");
        await ui.V2pnBlockAds.Should().BeTrue();
        await ui.V2pnSiteRules!.Single().Direct.Should().BeTrue();
        await ui.V2pnTemporaryRoutes!.Count.Should().BeEqualTo(1);
        ui.V2pnSiteRules.Single().Direct = false;
        await profile.Sites.Single().Direct.Should().BeTrue();
    }

    [Test]
    public async Task InvalidInputCannotEvictRulesOrChangeCustomRoute()
    {
        var ui = new UIItem();
        await V2pnRoutePlan.Set(ui, "*.invalid", false, true, 10, 60).Should().BeFalse();
        await V2pnRoutePlan.Set(ui, "example.org", false, true, 10, -1).Should().BeFalse();
        await V2pnRoutePlan.Set(ui, "test.exe", true, false, 10, 1441).Should().BeFalse();
        V2pnRoutePlan.Set(ui, "example.org", false, true, 10, 60);
        var custom = new RoutingItem { Id = "vendor", RuleSet = "[]" };
        await V2pnRoutePlan.Effective(custom, ui, 10)!.RuleSet.Should().BeEqualTo("[]");
    }

    [Test]
    public async Task LanIsUnchangedByDefaultAndRestrictedListenersBindOnlyLoopback()
    {
        var ui = new UIItem();
        var inbound = new InItem { LocalPort = 10808, AllowLANConn = true };
        await V2pnLan.Listener(ui).Should().BeEqualTo("0.0.0.0");
        await V2pnLan.Port(inbound).Should().BeEqualTo(10808);
        inbound.NewPort4LAN = true;
        await V2pnLan.Port(inbound).Should().BeEqualTo(10810);
        ui.V2pnTrustedLan = "trusted";
        await V2pnLan.Listener(ui).Should().BeEqualTo("127.0.0.1");
        var yaml = new YamlMappingNode();
        CoreConfigClashService.AddLanListener(yaml, inbound, V2pnLan.Listener(ui));
        await yaml["allow-lan"].ToString().Should().BeEqualTo("false");
        await yaml["listeners"][0]["listen"].ToString().Should().BeEqualTo("127.0.0.1");
        await inbound.AllowLANConn.Should().BeTrue();
    }

    [Test]
    [NotInParallel]
    public async Task BothGeneratedCoresKeepOrdinaryLanAndIsolateThePasswordProtectedPortWhenTrusted()
    {
        using var restore = new RestoreConfig();
        foreach (var core in new[] { ECoreType.Xray, ECoreType.sing_box })
        {
            var config = CoreConfigTestFactory.CreateConfig(core);
            CoreConfigTestFactory.BindAppManagerConfig(config);
            var inbound = config.Inbound.Single();
            inbound.AllowLANConn = true;
            inbound.NewPort4LAN = true;
            inbound.User = "test-lan";
            inbound.Pass = "fake-password";
            var node = CoreConfigTestFactory.CreateVmessNode(core);
            foreach (var trust in new string?[] { null, "test-network" })
            {
                config.UiItem.V2pnTrustedLan = trust;
                var context = CoreConfigTestFactory.CreateContext(config, node, core);
                var text = (core == ECoreType.Xray
                    ? new CoreConfigV2rayService(context).GenerateClientConfigContent()
                    : new CoreConfigSingboxService(context).GenerateClientConfigContent()).Data!.ToString()!;
                var listeners = JsonNode.Parse(text)!["inbounds"]!.AsArray();
                var portKey = core == ECoreType.Xray ? "port" : "listen_port";
                var local = listeners.Single(i => i![portKey]?.ToString() == "10808")!;
                var shared = listeners.Single(i => i![portKey]?.ToString() == "10810")!;
                await local["listen"]!.ToString().Should().BeEqualTo("127.0.0.1");
                await local.ToJsonString().Should().NotContain("fake-password");
                await shared["listen"]!.ToString().Should().BeEqualTo(trust == null ? "0.0.0.0" : "127.0.0.1");
                await shared.ToJsonString().Should().Contain("fake-password");
                await V2pnLan.LoopbackOnly(text, core).Should().BeEqualTo(trust != null);
            }
        }
    }

    [Test]
    public async Task TrustedNetworkRefusesWildcardMissingMalformedOrOverriddenListeners()
    {
        await V2pnLan.LoopbackOnly("""{"inbounds":[{"protocol":"mixed","listen":"127.0.0.1"},{"protocol":"tun"}]}""", ECoreType.Xray).Should().BeTrue();
        await V2pnLan.LoopbackOnly("""{"inbounds":[{"type":"mixed","listen":"127.0.0.1"}]}""", ECoreType.sing_box).Should().BeTrue();
        foreach (var raw in new[]
        {
            "{}", "bad", """{"inbounds":[{"protocol":"socks"}]}""",
            """{"inbounds":[{"protocol":"mixed","listen":"0.0.0.0"}]}""",
            """{"inbounds":[{"protocol":"mixed","listen":"127.0.0.1","Listen":"::"}]}""",
            """{"inbounds":[],"Inbounds":[{"protocol":"socks","listen":"0.0.0.0"}]}"""
        })
            await V2pnLan.LoopbackOnly(raw, ECoreType.Xray).Should().BeFalse();
        var yaml = new YamlMappingNode();
        CoreConfigClashService.AddLanListener(yaml, new InItem { LocalPort = 10808 }, "127.0.0.1");
        await V2pnLan.LoopbackOnly(YamlUtils.ToYaml(yaml), ECoreType.mihomo).Should().BeTrue();
        ((YamlMappingNode)yaml["listeners"][0]).Children["listen"] = new YamlScalarNode("*");
        await V2pnLan.LoopbackOnly(YamlUtils.ToYaml(yaml), ECoreType.mihomo).Should().BeFalse();
    }

    [Test]
    public async Task TrustedNetworkExpiryCancelsExistingStreamsAndDiscardsOldClientCounters()
    {
        const string address = "192.168.10.44";
        using var old = new V2pnLanRelay.Session(TimeSpan.FromMinutes(1));
        using var stream = CancellationTokenSource.CreateLinkedTokenSource(old.Token);
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var watch = stream.Token.Register(() => closed.TrySetResult());
        var previous = old.Enter(address)!;
        previous.Sent = 1024;
        old.Enter(address);
        await old.Clients().Single().Connections.Should().BeEqualTo(2);
        old.Renew(TimeSpan.Zero);
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await old.Clients().Count.Should().BeEqualTo(0);
        await old.Renew(TimeSpan.FromMinutes(1)).Should().BeFalse();
        await (old.Enter(address) == null).Should().BeTrue();

        using var current = new V2pnLanRelay.Session(TimeSpan.FromMinutes(1));
        current.Enter(address);
        Interlocked.Decrement(ref previous.Connections);
        await current.Clients().Single().Sent.Should().BeEqualTo(0L);
        await current.Clients().Single().Connections.Should().BeEqualTo(1);
        current.Dispose();
        await current.Token.IsCancellationRequested.Should().BeTrue();
        await current.Clients().Count.Should().BeEqualTo(0);
    }

    [Test]
    public async Task UnknownGatewayOtherNetworkAndOutsideSubnetAreRejected()
    {
        var gateway = IPAddress.Parse("192.168.10.1");
        var key = V2pnLan.Fingerprint("wifi", gateway, "a:b:c:d:e:f");
        var other = V2pnLan.Fingerprint("wifi", gateway, "a:b:c:d:e:1");
        var adapter = new V2pnLanAdapter("wifi", IPAddress.Parse("192.168.10.9"), 25, key);
        var peer = IPAddress.Parse("192.168.10.80");
        await (V2pnLan.Fingerprint("wifi", gateway, null) == null).Should().BeTrue();
        await (V2pnLan.Fingerprint("wifi", gateway, "00:00:00:00:00:00") == null).Should().BeTrue();
        await V2pnLan.Allows(adapter, key, peer).Should().BeTrue();
        await V2pnLan.Allows(adapter, other, peer).Should().BeFalse();
        await V2pnLan.Allows(adapter, key, IPAddress.Parse("192.168.10.128")).Should().BeFalse();
        await V2pnLan.Allows(adapter, key, IPAddress.Parse("203.0.113.1")).Should().BeFalse();
        await V2pnLan.Allows(adapter, key, IPAddress.IPv6Loopback).Should().BeFalse();
        await V2pnLan.Allows(adapter with { Key = null }, null, peer).Should().BeFalse();
    }
}

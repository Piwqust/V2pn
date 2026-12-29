namespace ServiceLib.Tests.CoreConfig;

public class XrayTemplateDetourTests
{
    [Test]
    [Arguments("localhost", false)]
    [Arguments("LOCALHOST.", false)]
    [Arguments("127.0.0.1", false)]
    [Arguments("::1", false)]
    [Arguments("10.0.0.14", false)]
    [Arguments("172.16.4.2", false)]
    [Arguments("192.168.10.22", false)]
    [Arguments("fd00::1", false)]
    [Arguments("fe80::2", false)]
    [Arguments("::ffff:192.168.1.1", false)]
    [Arguments("172.32.0.1", true)]
    [Arguments("proxy.example", true)]
    public async Task CurrentAndLegacySchemasRespectTheSameNetworkBoundary(string host, bool expected)
    {
        foreach (var schema in new[] { "flat", "servers", "vnext" })
        {
            var address = new JsonObject { ["address"] = host };
            var outbound = new JsonObject
            {
                ["settings"] = schema == "flat" ? address : new JsonObject { [schema] = new JsonArray(address) },
            };
            CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
            var detour = outbound["streamSettings"]?["sockopt"]?["dialerProxy"]?.ToString();
            await detour.Should().BeEqualTo(expected ? "bridge" : null);
            if (!expected)
                await outbound["streamSettings"].Should().BeNull();
        }
    }

    [Test]
    public async Task CurrentAddressTakesPriorityAndAnEmptyAddressFallsBackToLegacy()
    {
        var outbound = JsonNode.Parse("""
            { "settings": { "address": "192.168.1.1", "servers": [{ "address": "remote.example" }] } }
            """)!.AsObject();
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
        await outbound["streamSettings"].Should().BeNull();
        outbound["settings"]!["address"] = " ";
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
        await outbound["streamSettings"]!["sockopt"]!["dialerProxy"]!.ToString().Should().BeEqualTo("bridge");
    }

    [Test]
    [Arguments("127.0.0.1:51820", false)]
    [Arguments("[::1]:51820", false)]
    [Arguments("192.168.0.2:51820", false)]
    [Arguments("remote.example:51820", true)]
    public async Task WireGuardUsesPeerRatherThanItsLocalInterface(string peer, bool expected)
    {
        var outbound = JsonNode.Parse("""
            { "protocol": "wireguard", "settings": { "address": ["10.0.0.2/32"], "peers": [{}] } }
            """)!.AsObject();
        outbound["settings"]!["peers"]![0]!["endpoint"] = peer;
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
        var detour = outbound["streamSettings"]?["sockopt"]?["dialerProxy"]?.ToString();
        await detour.Should().BeEqualTo(expected ? "bridge" : null);
    }

    [Test]
    public async Task ExistingSocketOptionsAndExplicitDownloadDetourSurvive()
    {
        var outbound = JsonNode.Parse("""
            {
              "settings": { "address": "remote.example" },
              "streamSettings": {
                "sockopt": { "tcpFastOpen": true },
                "xhttpSettings": { "extra": { "downloadSettings": { "sockopt": { "dialerProxy": "pinned" } } } }
              }
            }
            """)!.AsObject();
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "replacement");
        var stream = outbound["streamSettings"]!;
        await stream["sockopt"]!["tcpFastOpen"]!.GetValue<bool>().Should().BeTrue();
        await stream["sockopt"]!["dialerProxy"]!.ToString().Should().BeEqualTo("bridge");
        var download = stream["xhttpSettings"]!["extra"]!["downloadSettings"]!;
        await download["sockopt"]!["dialerProxy"]!.ToString().Should().BeEqualTo("pinned");
    }

    [Test]
    public async Task NeverCreatesASelfReferenceOrDetoursLoopback()
    {
        var outbound = new JsonObject { ["tag"] = "bridge" };
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "bridge");
        await outbound["streamSettings"].Should().BeNull();
        outbound["protocol"] = "loopback";
        CoreConfigV2rayService.ApplyTemplateProxyDetour(outbound, "another");
        await outbound["streamSettings"].Should().BeNull();
    }

    [Test]
    [Arguments("localhost", false)]
    [Arguments("192.168.2.3", false)]
    [Arguments("remote.example", true)]
    public async Task GeneratedXrayTemplateUsesTheFlatAddress(string host, bool expected)
    {
        var config = CoreConfigTestFactory.CreateConfig(ECoreType.Xray);
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var node = CoreConfigTestFactory.CreateVmessNode(ECoreType.Xray);
        node.Address = host;
        var context = CoreConfigTestFactory.CreateContext(config, node, ECoreType.Xray) with
        {
            FullConfigTemplate = new FullConfigTemplateItem
            {
                Enabled = true, ProxyDetour = "bridge", AddProxyOnly = true,
                Config = """{"outbounds":[{"protocol":"freedom","tag":"bridge"}]}""",
            },
        };
        var result = new CoreConfigV2rayService(context).GenerateClientConfigContent();
        await result.Success.Should().BeTrue();
        var proxy = JsonNode.Parse(result.Data!.ToString()!)!["outbounds"]!.AsArray()
            .Single(row => row?["tag"]?.ToString() == Global.ProxyTag)!;
        await proxy["settings"]!["address"]!.ToString().Should().BeEqualTo(host);
        var detour = proxy["streamSettings"]?["sockopt"]?["dialerProxy"]?.ToString();
        await detour.Should().BeEqualTo(expected ? "bridge" : null);
    }
}

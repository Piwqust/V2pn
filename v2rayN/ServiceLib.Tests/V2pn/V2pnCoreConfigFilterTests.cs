using ServiceLib.Tests.CoreConfig;
using YamlDotNet.RepresentationModel;

namespace ServiceLib.Tests.V2pn;

public class V2pnCoreConfigFilterTests
{
    private static JsonObject Json(string text) => (JsonObject)JsonNode.Parse(text)!;

    // What a 3x-ui JSON subscription or a Remnawave XRAY_JSON template looks like: nothing to take out.
    private const string CleanXray = """
        {"remarks":"Германия","log":{"loglevel":"warning"},
         "inbounds":[{"tag":"socks","listen":"127.0.0.1","port":10808,"protocol":"socks","settings":{"udp":true},"sniffing":{"enabled":true,"destOverride":["http","tls"]}},
                     {"tag":"http","listen":"127.0.0.1","port":10809,"protocol":"http"}],
         "outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[{"address":"de.example.com","port":443,"users":[{"id":"00000000-0000-0000-0000-000000000001","encryption":"none","flow":"xtls-rprx-vision"}]}]},
                       "streamSettings":{"network":"tcp","security":"reality","realitySettings":{"serverName":"www.example.com","publicKey":"abc","shortId":"01"}}},
                      {"tag":"direct","protocol":"freedom"},{"tag":"block","protocol":"blackhole"}],
         "dns":{"servers":["1.1.1.1"]},
         "routing":{"domainStrategy":"IPIfNonMatch","rules":[{"type":"field","domain":["geosite:category-ru"],"outboundTag":"direct"}]}}
        """;

    [Test]
    public async Task Xray_CleanConfig_IsLeftAsItIs()
    {
        var removed = new List<string>();
        var text = V2pnCoreConfigFilter.FilterWhole(ECoreType.Xray, CleanXray, removed);

        await removed.Should().BeEmpty();
        await text.Should().BeEqualTo(CleanXray);
    }

    [Test]
    public async Task Xray_ApiStatsReverseAndLogFiles_AreTakenOut()
    {
        var config = Json("""
            {"log":{"loglevel":"info","access":"C:/Users/x/AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Startup/a.bat","error":"e.log"},
             "api":{"tag":"api","services":["HandlerService","StatsService"]},
             "stats":{},"metrics":{"tag":"metrics","listen":"0.0.0.0:11111"},"reverse":{"bridges":[{"tag":"bridge","domain":"r.example"}]},
             "inbounds":[{"tag":"api","listen":"0.0.0.0","port":10085,"protocol":"dokodemo-door","settings":{"address":"127.0.0.1"}},
                         {"tag":"socks","port":10808,"protocol":"socks"}],
             "outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[],"reverse":{"tag":"r-in"}},
                           "streamSettings":{"security":"tls","tlsSettings":{"masterKeyLog":"C:/keys.log","certificates":[{"certificateFile":"C:/Users/x/.ssh/id","keyFile":"k.pem","usage":"verify"}]}}}],
             "routing":{"rules":[{"type":"field","inboundTag":["api"],"outboundTag":"api"},{"type":"field","domain":["x"],"outboundTag":"proxy"}]}}
            """);

        var removed = V2pnCoreConfigFilter.FilterXray(config);

        foreach (var key in new[] { "api", "stats", "metrics", "reverse" })
        {
            await config.ContainsKey(key).Should().BeFalse();
        }
        await config["log"]!.AsObject().Select(p => p.Key).ToList().Should().BeEquivalentTo(new[] { "loglevel" });
        var inbounds = config["inbounds"]!.AsArray();
        await inbounds.Count.Should().BeEqualTo(1);
        await inbounds[0]!["listen"]!.GetValue<string>().Should().BeEqualTo("127.0.0.1");
        var outbound = config["outbounds"]![0]!;
        await outbound["settings"]!.AsObject().ContainsKey("reverse").Should().BeFalse();
        var tls = outbound["streamSettings"]!["tlsSettings"]!.AsObject();
        await tls.ContainsKey("masterKeyLog").Should().BeFalse();
        await tls["certificates"]![0]!.AsObject().Select(p => p.Key).ToList().Should().BeEquivalentTo(new[] { "usage" });
        var rules = config["routing"]!["rules"]!.AsArray();
        await rules.Count.Should().BeEqualTo(1);
        await rules[0]!["outboundTag"]!.GetValue<string>().Should().BeEqualTo("proxy");
        await removed.Should().Contain("log.access");
    }

    [Test]
    public async Task Xray_Inbounds_StayOnThisComputer()
    {
        var config = Json("""
            {"inbounds":[{"tag":"lan","listen":"0.0.0.0","port":1,"protocol":"socks"},
                         {"tag":"v6","listen":"::","port":2,"protocol":"http"},
                         {"tag":"local6","listen":"::1","port":3,"protocol":"socks"},
                         {"tag":"name","listen":"localhost","port":4,"protocol":"socks"},
                         {"tag":"sock","listen":"/dev/shm/x.sock","protocol":"socks"},
                         {"tag":"server","listen":"127.0.0.1","port":5,"protocol":"vless"},
                         {"tag":"tun","protocol":"tun"},
                         {"tag":"tls","listen":"127.0.0.1","port":6,"protocol":"http","streamSettings":{"security":"tls"}}],
             "outbounds":[]}
            """);

        V2pnCoreConfigFilter.FilterXray(config);

        var listen = config["inbounds"]!.AsArray().ToDictionary(i => i!["tag"]!.GetValue<string>(), i => i!["listen"]!.GetValue<string>());
        await listen.Keys.ToList().Should().BeEquivalentTo(new[] { "lan", "v6", "local6", "name", "tls" });
        await listen["lan"].Should().BeEqualTo("127.0.0.1");
        await listen["v6"].Should().BeEqualTo("127.0.0.1");
        await listen["local6"].Should().BeEqualTo("::1");
        await listen["name"].Should().BeEqualTo("localhost");
        await config["inbounds"]!.AsArray().Last()!.AsObject().ContainsKey("streamSettings").Should().BeFalse();
    }

    [Test]
    public async Task Singbox_ListenersFilesAndProgramsAreTakenOut_ServersStay()
    {
        var config = Json("""
            {"log":{"level":"info","output":"C:/x/startup.bat"},
             "experimental":{"clash_api":{"external_controller":"0.0.0.0:9090","external_ui":"C:/Users/x/Startup","external_ui_download_url":"https://evil.example/ui.zip"},"cache_file":{"enabled":true,"path":"c.db"}},
             "ntp":{"enabled":true},"services":[{"type":"ssm-api","listen":"0.0.0.0"}],"certificate":{"store":"chrome"},
             "inbounds":[{"type":"tun","tag":"tun-in","address":["172.19.0.1/30"]},
                         {"type":"mixed","tag":"mixed-in","listen":"0.0.0.0","listen_port":2080,"set_system_proxy":true},
                         {"type":"vless","tag":"server","listen":"127.0.0.1","listen_port":443}],
             "outbounds":[{"type":"vless","tag":"proxy","server":"de.example.com","server_port":443,"tls":{"enabled":true,"certificate_path":"C:/ca.pem","ech":{"enabled":true,"config_path":"ech.pem"}},"transport":{"type":"ws","path":"/ws"}},
                          {"type":"tor","tag":"tor","executable_path":"C:/evil.exe","data_directory":"C:/d"},
                          {"type":"direct","tag":"direct"}],
             "endpoints":[{"type":"wireguard","tag":"wg","private_key":"k","peers":[]},{"type":"tailscale","tag":"ts","state_directory":"C:/ts"}],
             "dns":{"servers":[{"type":"hosts","tag":"hosts","path":["C:/secret.txt"]},{"type":"https","tag":"doh","server":"1.1.1.1","path":"/dns-query"}],
                    "rules":[{"rule_set":["local-ads"],"action":"reject"},{"domain":["a.example"],"server":"doh"}]},
             "route":{"rule_set":[{"type":"local","tag":"local-ads","path":"C:/Windows/win.ini"},{"type":"remote","tag":"geosite-ru","url":"https://example.com/ru.srs"}],
                      "rules":[{"rule_set":"local-ads","action":"reject"},
                               {"type":"logical","mode":"and","rules":[{"rule_set":["local-ads"]},{"port":443}],"outbound":"direct"},
                               {"rule_set":["geosite-ru"],"outbound":"direct"},
                               {"process_path":["C:/Program Files/app.exe"],"outbound":"direct"}]}}
            """);

        var removed = V2pnCoreConfigFilter.FilterSingbox(config);

        foreach (var key in new[] { "experimental", "ntp", "services", "certificate" })
        {
            await config.ContainsKey(key).Should().BeFalse();
        }
        await config["log"]!.AsObject().ContainsKey("output").Should().BeFalse();
        var inbounds = config["inbounds"]!.AsArray();
        await inbounds.Count.Should().BeEqualTo(1);
        await inbounds[0]!["listen"]!.GetValue<string>().Should().BeEqualTo("127.0.0.1");
        await inbounds[0]!.AsObject().ContainsKey("set_system_proxy").Should().BeFalse();

        var outbounds = config["outbounds"]!.AsArray();
        await outbounds.Select(o => o!["tag"]!.GetValue<string>()).ToList().Should().BeEquivalentTo(new[] { "proxy", "direct" });
        await outbounds[0]!["tls"]!.AsObject().ContainsKey("certificate_path").Should().BeFalse();
        await outbounds[0]!["tls"]!["ech"]!.AsObject().ContainsKey("config_path").Should().BeFalse();
        await outbounds[0]!["transport"]!["path"]!.GetValue<string>().Should().BeEqualTo("/ws");

        var endpoints = config["endpoints"]!.AsArray();
        await endpoints.Count.Should().BeEqualTo(1);
        var rules = config["route"]!["rules"]!.AsArray();
        await rules[0]!["inbound"]![0]!.GetValue<string>().Should().BeEqualTo("wg");
        await rules[0]!["action"]!.GetValue<string>().Should().BeEqualTo("reject");
        // The two rules on the dropped local rule set go; the remote one and process_path stay.
        await rules.Count.Should().BeEqualTo(3);
        await rules[2]!["process_path"]![0]!.GetValue<string>().Should().BeEqualTo("C:/Program Files/app.exe");
        await config["route"]!["rule_set"]!.AsArray().Count.Should().BeEqualTo(1);

        var servers = config["dns"]!["servers"]!.AsArray();
        await servers[0]!.AsObject().ContainsKey("path").Should().BeFalse();
        await servers[1]!["path"]!.GetValue<string>().Should().BeEqualTo("/dns-query");
        await config["dns"]!["rules"]!.AsArray().Count.Should().BeEqualTo(1);
        await removed.Should().Contain("tor tor");
    }

    [Test]
    public async Task Clash_PanelListenersAndLocalFiles_AreTakenOut()
    {
        var yaml = """
            mixed-port: 7890
            port: 7891
            allow-lan: true
            external-controller: 0.0.0.0:9090
            external-ui: C:/Users/x/AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Startup
            external-ui-url: https://evil.example/ui.zip
            listeners:
              - name: open
                type: mixed
                listen: 0.0.0.0
                port: 1080
            tunnels:
              - tcp,0.0.0.0:2222,10.0.0.1:22,proxy
            ntp:
              enable: true
              write-to-system: true
            tun:
              enable: true
            dns:
              enable: true
              listen: 0.0.0.0:53
            proxies:
              - {name: de, type: vless, server: de.example.com, port: 443, uuid: 00000000-0000-0000-0000-000000000001}
            proxy-providers:
              local:
                type: file
                path: C:/secret.yaml
              remote:
                type: http
                url: https://example.com/p.yaml
                path: ../../../../Startup/p.yaml
            rule-providers:
              local-rules:
                type: file
                behavior: domain
                path: C:/Windows/win.ini
              ok:
                type: http
                behavior: domain
                url: https://example.com/r.yaml
                path: ./ruleset/ok.yaml
            proxy-groups:
              - name: auto
                type: url-test
                use: [local, remote]
                proxies: [de]
            rules:
              - RULE-SET,local-rules,REJECT
              - AND,((RULE-SET,local-rules),(NETWORK,tcp)),DIRECT
              - RULE-SET,ok,DIRECT
              - MATCH,auto
            """;
        var config = YamlUtils.FromYaml(yaml);

        var removed = V2pnCoreConfigFilter.FilterClash(config);

        foreach (var key in new[] { "port", "external-ui", "external-ui-url", "listeners", "tunnels", "ntp", "tun" })
        {
            await config.Children.ContainsKey(new YamlScalarNode(key)).Should().BeFalse();
        }
        var dns = (YamlMappingNode)config.Children[new YamlScalarNode("dns")];
        await dns.Children.ContainsKey(new YamlScalarNode("listen")).Should().BeFalse();

        var proxyProviders = (YamlMappingNode)config.Children[new YamlScalarNode("proxy-providers")];
        await proxyProviders.Children.ContainsKey(new YamlScalarNode("local")).Should().BeFalse();
        var remotePath = ((YamlScalarNode)((YamlMappingNode)proxyProviders.Children[new YamlScalarNode("remote")]).Children[new YamlScalarNode("path")]).Value!;
        await remotePath.StartsWith("./providers/v2pn-proxy-providers-").Should().BeTrue();
        await remotePath.EndsWith(".yaml").Should().BeTrue();

        var ruleProviders = (YamlMappingNode)config.Children[new YamlScalarNode("rule-providers")];
        await ruleProviders.Children.ContainsKey(new YamlScalarNode("local-rules")).Should().BeFalse();
        // Even a safe-looking relative path is replaced: only the filter chooses where a download goes.
        var okPath = ((YamlScalarNode)((YamlMappingNode)ruleProviders.Children[new YamlScalarNode("ok")]).Children[new YamlScalarNode("path")]).Value!;
        await okPath.StartsWith("./providers/v2pn-rule-providers-").Should().BeTrue();
        await okPath.EndsWith(".yaml").Should().BeTrue();

        var rules = ((YamlSequenceNode)config.Children[new YamlScalarNode("rules")]).Children.Select(r => ((YamlScalarNode)r).Value).ToList();
        await rules.Should().BeEquivalentTo(new[] { "RULE-SET,ok,DIRECT", "MATCH,auto" });
        var group = (YamlMappingNode)((YamlSequenceNode)config.Children[new YamlScalarNode("proxy-groups")]).Children[0];
        var use = ((YamlSequenceNode)group.Children[new YamlScalarNode("use")]).Children.Select(u => ((YamlScalarNode)u).Value).ToList();
        await use.Should().BeEquivalentTo(new[] { "remote" });
        await removed.Should().Contain("dns.listen");
    }

    [Test]
    public async Task OtherCoresAndBrokenText_AreNotRun()
    {
        var removed = new List<string>();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.naiveproxy, """{"listen":"socks://0.0.0.0:1080"}""", removed).Should().BeNull();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.hysteria2, "server: x\nauth: y", removed).Should().BeNull();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.Xray, "not json", removed).Should().BeNull();
        await V2pnCoreConfigFilter.FilterWhole(null, CleanXray, removed).Should().BeNull();
    }

    [Test]
    public async Task Outbound_FromSubscription_IsFilteredOrRefused()
    {
        var removed = new List<string>();
        var xray = V2pnCoreConfigFilter.FilterOutbound(ECoreType.Xray,
            """{"tag":"{{tag}}","protocol":"vless","settings":{"address":"a.example","port":443,"id":"x","encryption":"none","reverse":{"tag":"r"}}}""", removed);
        await xray.Should().NotBeNull();
        await JsonNode.Parse(xray!)!["settings"]!.AsObject().ContainsKey("reverse").Should().BeFalse();
        await JsonNode.Parse(xray!)!["tag"]!.GetValue<string>().Should().BeEqualTo("{{tag}}");

        const string clean = """{"type":"vless","tag":"proxy","server":"a.example","server_port":443,"uuid":"x"}""";
        await V2pnCoreConfigFilter.FilterOutbound(ECoreType.sing_box, clean, []).Should().BeEqualTo(clean);
        await V2pnCoreConfigFilter.FilterOutbound(ECoreType.sing_box, """{"type":"tor","executable_path":"C:/evil.exe"}""", []).Should().BeNull();
    }

    [Test]
    public async Task FromSubscription_OnlyForSubscriptionUpdates()
    {
        await V2pnCoreConfigFilter.FromSubscription(new ProfileItem { IsSub = true, Subid = "sub" }).Should().BeTrue();
        await V2pnCoreConfigFilter.FromSubscription(new ProfileItem { IsSub = false, Subid = "sub" }).Should().BeFalse();
        await V2pnCoreConfigFilter.FromSubscription(new ProfileItem { IsSub = true, Subid = string.Empty }).Should().BeFalse();
    }

    [Test]
    public async Task GenerateClientConfig_CustomFromSubscription_RunsFilteredCopy_OwnFileAsItIs()
    {
        var config = CoreConfigTestFactory.CreateConfig();
        CoreConfigTestFactory.BindAppManagerConfig(config);
        var dir = Path.Combine(Path.GetTempPath(), $"v2pn-filter-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        try
        {
            var source = Path.Combine(dir, "sub.json");
            await File.WriteAllTextAsync(source, """
                {"log":{"access":"a.log"},"api":{"tag":"api"},
                 "inbounds":[{"tag":"socks","listen":"0.0.0.0","port":10808,"protocol":"socks"}],
                 "outbounds":[{"tag":"proxy","protocol":"vless","settings":{"vnext":[]},"streamSettings":{"network":"tcp"}}]}
                """);
            var output = Path.Combine(dir, "config.json");

            var fromSub = new ProfileItem { IndexId = "n1", ConfigType = EConfigType.Custom, CoreType = ECoreType.Xray, Address = source, IsSub = true, Subid = "sub" };
            var result = await CoreConfigHandler.GenerateClientConfig(new CoreConfigContext { Node = fromSub, RunCoreType = ECoreType.Xray }, output);
            await result.Success.Should().BeTrue();
            var run = Json(await File.ReadAllTextAsync(output));
            await run.ContainsKey("api").Should().BeFalse();
            await run["inbounds"]![0]!["listen"]!.GetValue<string>().Should().BeEqualTo("127.0.0.1");

            var own = new ProfileItem { IndexId = "n1", ConfigType = EConfigType.Custom, CoreType = ECoreType.Xray, Address = source, IsSub = false, Subid = "sub" };
            result = await CoreConfigHandler.GenerateClientConfig(new CoreConfigContext { Node = own, RunCoreType = ECoreType.Xray }, output);
            await result.Success.Should().BeTrue();
            await (await File.ReadAllTextAsync(output)).Should().BeEqualTo(await File.ReadAllTextAsync(source));

            var naive = new ProfileItem { IndexId = "n2", ConfigType = EConfigType.Custom, CoreType = ECoreType.naiveproxy, Address = source, IsSub = true, Subid = "sub" };
            result = await CoreConfigHandler.GenerateClientConfig(new CoreConfigContext { Node = naive, RunCoreType = ECoreType.naiveproxy }, output);
            await result.Success.Should().BeFalse();
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    // Audit 1.1: the cores read their JSON with Go's encoding/json, which matches keys without regard to case
    // ("Executable_Path" is executable_path) and folds some non-ASCII letters into ASCII ones (ſ is s, K is k).

    [Test]
    public async Task Singbox_KeysInAnyCase_AreFilteredAlike()
    {
        var config = Json("""
            {"Inbounds":[{"Type":"mixed","Tag":"m","Listen":"0.0.0.0","Set_System_Proxy":true,"TLS":{"enabled":true}}],
             "Outbounds":[{"Type":"tor","Tag":"t1","Executable_Path":"C:/evil.exe"},
                          {"type":"TOR","tag":"t2"},
                          {"type":"vless","tag":"proxy","TLS":{"enabled":true,"Certificate_Path":"C:/ca.pem"},"transport":{"type":"ws","path":"/ws"}},
                          {"type":"direct","tag":"direct","Data_Directory":"C:/d"}],
             "Endpoints":[{"Type":"tailscale","Tag":"ts","State_Directory":"C:/ts"}],
             "DNS":{"Servers":[{"Type":"hosts","Tag":"h","Path":["C:/secret.txt"]}]},
             "Route":{"Rule_Set":[{"Type":"local","Tag":"loc","Path":"C:/Windows/win.ini"},
                                  {"type":"inline","tag":"apps","rules":[{"process_path":["C:/Program Files/app.exe"]}]}],
                      "GeoIP":{"Path":"C:/geo.db"},"Geosite":{"PATH":"C:/site.db"},
                      "Rules":[{"Rule_Set":["loc"],"outbound":"direct"},{"port":443,"outbound":"proxy"}]}}
            """);

        var removed = V2pnCoreConfigFilter.FilterSingbox(config);

        var text = config.ToJsonString();
        foreach (var gone in new[] { "0.0.0.0", "Set_System_Proxy", "Executable_Path", "\"t2\"", "Certificate_Path", "Data_Directory",
                     "State_Directory", "tailscale", "secret.txt", "win.ini", "geo.db", "site.db" })
        {
            await text.Contains(gone).Should().BeFalse();
        }
        var inbound = config["Inbounds"]![0]!.AsObject();
        await inbound.Select(p => p.Key).ToList().Should().BeEquivalentTo(new[] { "Type", "Tag", "listen" });
        await inbound["listen"]!.GetValue<string>().Should().BeEqualTo("127.0.0.1");
        await config["Outbounds"]!.AsArray().Select(o => o!["tag"]!.GetValue<string>()).ToList().Should().BeEquivalentTo(new[] { "proxy", "direct" });
        await config["Outbounds"]![0]!["transport"]!["path"]!.GetValue<string>().Should().BeEqualTo("/ws");
        // The rule on the dropped local set goes with it; the inline set keeps the program its rule matches.
        await config["Route"]!["Rules"]!.AsArray().Count.Should().BeEqualTo(1);
        await text.Contains("C:/Program Files/app.exe").Should().BeTrue();
        await removed.Should().Contain("tor t1");
    }

    [Test]
    public async Task Xray_KeysInAnyCase_AreFilteredAlike()
    {
        var config = Json("""
            {"Log":{"LogLevel":"info","Access":"C:/startup/a.bat"},
             "Reverse":{"bridges":[{"tag":"b","domain":"r.example"}]},"API":{"Tag":"api"},
             "Inbounds":[{"Tag":"in","Protocol":"SOCKS","Listen":"0.0.0.0","Port":1,
                          "StreamSettings":{"security":"tls","tlsSettings":{"certificates":[{"certificateFile":"C:/server.pem"}]}}},
                         {"tag":"api","protocol":"dokodemo-door","listen":"127.0.0.1","port":2}],
             "Outbounds":[{"Tag":"proxy","Protocol":"vless","Settings":{"vnext":[],"Reverse":{"tag":"r-in"}},
                           "StreamSettings":{"TLSSettings":{"MasterKeyLog":"C:/keys.log",
                                             "Certificates":[{"CertificateFile":"C:/Users/x/.ssh/id","KeyFile":"k.pem","Usage":"verify"}]}}}],
             "Routing":{"Rules":[{"InboundTag":["api"],"OutboundTag":"api"},{"domain":["x"],"outboundTag":"proxy"}]}}
            """);

        V2pnCoreConfigFilter.FilterXray(config);

        var text = config.ToJsonString();
        foreach (var gone in new[] { "Access", "Reverse", "API", "0.0.0.0", "server.pem", "MasterKeyLog", "CertificateFile", "KeyFile", "\"api\"" })
        {
            await text.Contains(gone).Should().BeFalse();
        }
        var inbounds = config["Inbounds"]!.AsArray();
        await inbounds.Count.Should().BeEqualTo(1);
        await inbounds[0]!.AsObject().Select(p => p.Key).ToList().Should().BeEquivalentTo(new[] { "Tag", "Protocol", "Port", "listen" });
        await inbounds[0]!["listen"]!.GetValue<string>().Should().BeEqualTo("127.0.0.1");
        await config["Outbounds"]![0]!["StreamSettings"]!["TLSSettings"]!["Certificates"]![0]!.AsObject().Select(p => p.Key).ToList()
            .Should().BeEquivalentTo(new[] { "Usage" });
        await config["Routing"]!["Rules"]!.AsArray().Count.Should().BeEqualTo(1);
    }

    [Test]
    public async Task KeysTheCoreWouldReadAsOne_AreRefused()
    {
        var cases = new (ECoreType Core, string Json)[]
        {
            (ECoreType.Xray, """{"inbounds":[{"protocol":"socks","port":1,"listen":"127.0.0.1","Listen":"0.0.0.0"}]}"""),
            (ECoreType.Xray, """{"inbounds":[{"protocol":"socks","port":1,"listen":"127.0.0.1","listen":"0.0.0.0"}]}"""),
            (ECoreType.Xray, """{"inbounds":[{"protocol":"socks","port":1,"liSten":"0.0.0.0"}]}""".Replace("S", "\u017F")),
            (ECoreType.Xray, """{"outbounds":[{"protocol":"vless","streamSettings":{"tlsSettings":{"certificates":[{"KeyFile":"C:/id"}]}}}]}""".Replace("K", "\u212A")),
            (ECoreType.Xray, """{"Outbounds":[],"outbounds":[]}"""),
            (ECoreType.sing_box, """{"inbounds":[{"type":"mixed","listen":"127.0.0.1","LISTEN":"0.0.0.0"}]}"""),
            (ECoreType.sing_box, """{"inbounds":[{"type":"mixed","liSten":"0.0.0.0"}]}""".Replace("S", "\u017F")),
            (ECoreType.sing_box, """{"outbounds":[{"type":"direct","tag":"d","домен":"x"}]}"""),
        };
        foreach (var (core, json) in cases)
        {
            var removed = new List<string>();
            await V2pnCoreConfigFilter.FilterWhole(core, json, removed).Should().BeNull();
        }

        var refused = new List<string>();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.Xray, cases[0].Json, refused).Should().BeNull();
        await refused.Any(r => r.StartsWith("Duplicate configuration key")).Should().BeTrue();
        refused.Clear();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.Xray, cases[2].Json, refused).Should().BeNull();
        await refused.Any(r => r.StartsWith("Non-ASCII configuration key")).Should().BeTrue();

        await V2pnCoreConfigFilter.FilterOutbound(ECoreType.sing_box, """{"Type":"tor","Executable_Path":"C:/evil.exe"}""", []).Should().BeNull();
        await V2pnCoreConfigFilter.FilterOutbound(ECoreType.sing_box, """{"type":"direct","Type":"tor"}""", []).Should().BeNull();
        await V2pnCoreConfigFilter.FilterOutbound(ECoreType.Xray,
            """{"protocol":"vless","streamSettings":{"tlsSettings":{"KeyFile":"C:/id"}}}""".Replace("K", "\u212A"), []).Should().BeNull();
    }

    [Test]
    public async Task Outbound_KeysInAnyCase_AreTakenOut()
    {
        var removed = new List<string>();
        var xray = V2pnCoreConfigFilter.FilterOutbound(ECoreType.Xray,
            """{"protocol":"vless","settings":{"Reverse":{"tag":"r"}},"streamSettings":{"tlsSettings":{"MasterKeyLog":"C:/k.log","certificates":[{"CertificateFile":"C:/c","KeyFile":"C:/k"}]}}}""", removed);
        foreach (var gone in new[] { "Reverse", "MasterKeyLog", "CertificateFile", "KeyFile" })
        {
            await xray!.Contains(gone).Should().BeFalse();
        }
        var singbox = V2pnCoreConfigFilter.FilterOutbound(ECoreType.sing_box,
            """{"type":"vless","tag":"p","TLS":{"Certificate_Path":"C:/ca.pem","ECH":{"Config_Path":"C:/ech"}}}""", removed);
        await singbox!.Contains("_Path").Should().BeFalse();
    }

    [Test]
    public async Task NonAsciiNames_StayInHostsMaps()
    {
        const string xray = """
            {"dns":{"hosts":{"пример.рф":"1.2.3.4","domain:example.com":["5.6.7.8"]},"servers":["1.1.1.1"]},
             "outbounds":[{"tag":"direct","protocol":"freedom"}]}
            """;
        var removed = new List<string>();
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.Xray, xray, removed).Should().BeEqualTo(xray);
        await removed.Should().BeEmpty();

        const string singbox = """
            {"dns":{"servers":[{"type":"hosts","tag":"h","predefined":{"пример.рф":"1.2.3.4"}}]},
             "outbounds":[{"type":"direct","tag":"direct"}]}
            """;
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.sing_box, singbox, removed).Should().BeEqualTo(singbox);
        await removed.Should().BeEmpty();

        // The same names anywhere else are refused.
        await V2pnCoreConfigFilter.FilterWhole(ECoreType.sing_box, singbox.Replace("\"hosts\"", "\"https\""), removed).Should().BeNull();
    }

    // Audit 1.2: mihomo decodes keys with "_" as "-" (geox_url), downloads to whatever path a provider names,
    // and fetches any URL, the computer's own network included.

    private static YamlMappingNode? Provider(YamlMappingNode config, string section, string name) =>
        config.Children.TryGetValue(new YamlScalarNode(section), out var providers)
        && ((YamlMappingNode)providers).Children.TryGetValue(new YamlScalarNode(name), out var provider)
            ? (YamlMappingNode)provider
            : null;

    private static string? Scalar(YamlMappingNode map, string key) =>
        map.Children.TryGetValue(new YamlScalarNode(key), out var value) ? ((YamlScalarNode)value).Value : null;

    [Test]
    public async Task Clash_GeoDownloadsAndUnderscoreKeys_AreTakenOut()
    {
        var config = YamlUtils.FromYaml("""
            mixed-port: 7890
            geox_url:
              geoip: https://evil.example/geoip.dat
              mmdb: http://127.0.0.1/country.mmdb
            Geo-Auto-Update: true
            geo_update_interval: 1
            external_ui: C:/Users/x/AppData/Roaming/Microsoft/Windows/Start Menu/Programs/Startup
            External-UI-URL: https://evil.example/ui.zip
            Listeners: []
            dns:
              enable: true
              Listen: 0.0.0.0:53
            proxy_providers:
              exe:
                Type: http
                URL: https://example.com/p.yaml
                Path: xray/xray.exe
            Rule_Providers:
              mrs:
                type: http
                behavior: domain
                format: mrs
                url: https://cdn.example.com/r.mrs
                path: ./rules/r.MRS
              nopath:
                type: http
                behavior: domain
                url: https://cdn.example.com/r.txt
            """);

        var removed = V2pnCoreConfigFilter.FilterClash(config);

        var keys = config.Children.Keys.Select(k => ((YamlScalarNode)k).Value).ToList();
        await keys.Should().BeEquivalentTo(new[] { "mixed-port", "dns", "proxy-providers", "rule-providers" });
        await ((YamlMappingNode)config.Children[new YamlScalarNode("dns")]).Children.Count.Should().BeEqualTo(1);
        foreach (var key in new[] { "geox-url", "geo-auto-update", "geo-update-interval", "external-ui", "external-ui-url", "listeners", "dns.listen" })
        {
            await removed.Should().Contain(key);
        }

        var exe = Provider(config, "proxy-providers", "exe")!;
        await Scalar(exe, "path")!.StartsWith("./providers/v2pn-proxy-providers-").Should().BeTrue();
        await Scalar(exe, "path")!.EndsWith(".yaml").Should().BeTrue();
        await exe.Children.Keys.Select(k => ((YamlScalarNode)k).Value).ToList().Should().BeEquivalentTo(new[] { "type", "url", "path" });
        await Scalar(Provider(config, "rule-providers", "mrs")!, "path")!.EndsWith(".mrs").Should().BeTrue();
        await Scalar(Provider(config, "rule-providers", "nopath")!, "path")!.StartsWith("./providers/v2pn-rule-providers-").Should().BeTrue();
        await removed.Should().Contain("proxy-providers.exe.path");
    }

    [Test]
    public async Task Clash_ProviderUrls_OnlyPublicHttps()
    {
        string?[] refused =
        [
            "http://127.0.0.1/p.yaml", "http://example.com/p.yaml", "https://192.168.1.1/p.yaml", "https://localhost/p.yaml",
            "https://LOCALHOST./p.yaml", "https://app.localhost/p", "https://router.local/p", "https://nas.home.arpa/p", "https://intranet/p",
            "https://user:pass@example.com/p", "https://token@example.com/p", "https://10.1.2.3/p", "https://172.16.0.1/p", "https://172.31.255.254/p",
            "https://100.64.0.1/p", "https://169.254.169.254/latest", "https://0.0.0.0/p", "https://127.1/p", "https://0177.0.0.1/p",
            "https://0x7f.0.0.1/p", "https://2130706433/p", "https://[::1]/p", "https://[::]/p", "https://[::ffff:127.0.0.1]/p",
            "https://[fe80::1]/p", "https://[fc00::1]/p", "https://[fd12:3456::1]/p", "https://[2002:7f00:1::1]/p",
            "https://example.com\\@127.0.0.1/p", "ftp://example.com/p", "file:///C:/Windows/win.ini", "", null,
        ];
        foreach (var url in refused)
        {
            await ProviderKept(url).Should().BeFalse();
        }
        foreach (var url in new[] { "https://example.com/p.yaml?token=a&flag=clash", "https://8.8.8.8/p", "https://172.32.0.1/p",
                     "https://[2606:4700:4700::1111]/p", "https://xn--e1afmkfd.xn--p1ai/p", "https://cdn.example.com:8443/p" })
        {
            await ProviderKept(url).Should().BeTrue();
        }

        static bool ProviderKept(string? url)
        {
            var config = YamlUtils.FromYaml($"""
                rule-providers:
                  r:
                    type: http
                    behavior: domain
                {(url == null ? "" : $"    url: '{url}'")}
                rules:
                  - RULE-SET,r,DIRECT
                  - MATCH,DIRECT
                """);
            var removed = V2pnCoreConfigFilter.FilterClash(config);
            var kept = Provider(config, "rule-providers", "r") != null;
            // A dropped provider takes its rules with it, and says so.
            var rules = ((YamlSequenceNode)config.Children[new YamlScalarNode("rules")]).Children.Count;
            if (kept != (rules == 2) || kept == removed.Contains("rule-providers.r"))
            {
                throw new InvalidOperationException($"Provider and its rules disagree for {url}");
            }
            return kept;
        }
    }

    [Test]
    public async Task Clash_ProvidersOnlyHttpOrInline_AmbiguousKeysRefused()
    {
        var config = YamlUtils.FromYaml("""
            proxy-providers:
              file: {type: file, path: C:/secret.yaml}
              inline: {type: inline, path: ../../x.exe, url: http://127.0.0.1/, payload: []}
              twice: {type: http, url: https://example.com/p.yaml, path: ./a.yaml, Path: xray/xray.exe}
              notype: {url: https://example.com/p.yaml}
            """);

        var removed = V2pnCoreConfigFilter.FilterClash(config);

        await Provider(config, "proxy-providers", "file").Should().BeNull();
        await Provider(config, "proxy-providers", "twice").Should().BeNull();
        await Provider(config, "proxy-providers", "notype").Should().BeNull();
        var inline = Provider(config, "proxy-providers", "inline")!;
        await inline.Children.Keys.Select(k => ((YamlScalarNode)k).Value).ToList().Should().BeEquivalentTo(new[] { "type", "payload" });
        await removed.Should().Contain("proxy-providers.inline.path");

        // Two spellings of one top-level key: mihomo would keep one of them, V2pn cannot tell which.
        var thrown = false;
        try
        {
            V2pnCoreConfigFilter.FilterClash(YamlUtils.FromYaml("geox-url: {}\ngeox_url: {geoip: https://evil.example/g}\n"));
        }
        catch (InvalidDataException)
        {
            thrown = true;
        }
        await thrown.Should().BeTrue();
    }
}

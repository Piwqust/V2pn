using YamlDotNet.RepresentationModel;

namespace ServiceLib;

/// <summary>
/// V2pn: a whole core config that came with a subscription is the provider's text, and the cores treat their
/// config as trusted. Unfiltered, it can open a proxy or the core's API to the whole network, write files
/// (logs, TLS key logs, downloaded web panels), read local files, run a program (sing-box tor) or let the
/// server open connections back into this computer (Xray reverse, sing-box endpoints).
/// Before such a config runs, V2pn keeps only how to reach the provider's servers and how to route to them;
/// listeners stay on this computer. Configs the person imported from their own files are not touched.
/// </summary>
public static class V2pnCoreConfigFilter
{
    /// <summary>
    /// A node whose config came with a subscription update, not from the person's own file: still in its subscription,
    /// or moved out of it (<see cref="ProfileItem.V2pnFromSub"/>).
    /// </summary>
    public static bool FromSubscription(ProfileItem node) => node.IsSub && (node.Subid.IsNotEmpty() || node.V2pnFromSub);

    /// <summary>
    /// A whole Xray or sing-box config from a subscription, ready to run, or null when V2pn does not run it:
    /// another core (V2pn cannot check its configs) or text that is not a config.
    /// </summary>
    /// <param name="allowTop">Top-level keys the subscription's partner may keep besides the usual ones (its reviewed core.json).</param>
    public static string? FilterWhole(ECoreType? core, string text, List<string> removed, IReadOnlyCollection<string>? allowTop = null)
    {
        if (core is not (ECoreType.Xray or ECoreType.sing_box) || JsonUtils.ParseJson(text) is not JsonObject config)
        {
            return null;
        }
        List<string> found;
        try
        {
            found = core == ECoreType.Xray ? FilterXray(config) : FilterSingbox(config, allowTop);
        }
        catch (JsonException ex)
        {
            removed.Add(ex.Message);
            return null;
        }
        removed.AddRange(found);
        return found.Count == 0 ? text : JsonUtils.Serialize(config);
    }

    /// <summary>
    /// A single outbound (a sing-box endpoint too) from a subscription, or null when it may not run at all.
    /// </summary>
    public static string? FilterOutbound(ECoreType? core, string text, List<string> removed)
    {
        if (JsonUtils.ParseJson(text) is not JsonObject outbound)
        {
            return null;
        }
        try
        {
            ValidateKeys(outbound);
        }
        catch (JsonException ex)
        {
            removed.Add(ex.Message);
            return null;
        }
        var found = new List<string>();
        if (core == ECoreType.sing_box)
        {
            var type = Str(Get(outbound, "type"));
            if (Equal(type, "tor") || Equal(type, "tailscale"))
            {
                removed.Add($"{type} {Str(Get(outbound, "tag"))}".TrimEnd());
                return null;
            }
            RemoveKeys(outbound, SingboxFileKey, found, Name(outbound, "type"));
        }
        else
        {
            RemoveKeys(outbound, XrayOutboundKey, found, Name(outbound, "protocol"));
        }
        removed.AddRange(found);
        return found.Count == 0 ? text : JsonUtils.Serialize(outbound);
    }

    #region Xray

    private static readonly HashSet<string> XrayTop = new(StringComparer.OrdinalIgnoreCase)
    {
        "remarks", "log", "dns", "routing", "policy", "inbounds", "outbounds", "observatory", "burstObservatory", "fakedns",
    };

    private static readonly HashSet<string> XrayInbounds = new(StringComparer.OrdinalIgnoreCase)
    {
        "socks", "http", "mixed", "dokodemo-door", "tunnel",
    };

    // Files read or written by an outbound, and VLESS reverse, which makes this computer a bridge the server
    // opens connections through.
    private static bool XrayOutboundKey(string key) =>
        Equal(key, "certificateFile") || Equal(key, "keyFile") || Equal(key, "masterKeyLog") || Equal(key, "reverse");

    /// <summary>Filters an Xray config in place; returns what was taken out.</summary>
    public static List<string> FilterXray(JsonObject config)
    {
        var removed = new List<string>();
        ValidateKeys(config, ECoreType.Xray);
        var apiTag = Str(Get(Get(config, "api") as JsonObject, "tag"));

        foreach (var key in config.Select(p => p.Key).ToList())
        {
            if (!XrayTop.Contains(key))
            {
                config.Remove(key);
                removed.Add(key);
            }
        }

        if (Get(config, "log") is JsonObject log)
        {
            foreach (var key in log.Select(p => p.Key).Where(k => !Equal(k, "loglevel") && !Equal(k, "dnsLog") && !Equal(k, "maskAddress")).ToList())
            {
                log.Remove(key);
                removed.Add($"log.{key}");
            }
        }
        else if (RemoveAll(config, "log"))
        {
            removed.Add("log");
        }

        if (Get(config, "inbounds") is JsonArray inbounds)
        {
            for (var i = inbounds.Count - 1; i >= 0; i--)
            {
                if (inbounds[i] is not JsonObject inbound)
                {
                    inbounds.RemoveAt(i);
                    removed.Add("inbound");
                    continue;
                }
                var name = Name(inbound, "protocol", "inbound");
                if (!XrayInbounds.Contains(Str(Get(inbound, "protocol")) ?? string.Empty)
                    || (apiTag != null && Str(Get(inbound, "tag")) == apiTag)
                    || !KeepLocal(inbound, removed, name))
                {
                    inbounds.RemoveAt(i);
                    removed.Add(name);
                    continue;
                }
                if (RemoveAll(inbound, "streamSettings"))
                {
                    removed.Add($"{name}: streamSettings");
                }
            }
        }
        else if (RemoveAll(config, "inbounds"))
        {
            removed.Add("inbounds");
        }

        if (Get(config, "outbounds") is JsonArray outbounds)
        {
            foreach (var outbound in outbounds.OfType<JsonObject>())
            {
                RemoveKeys(outbound, XrayOutboundKey, removed, Name(outbound, "protocol"));
            }
        }

        // Rules that led to the API go with it.
        if (apiTag != null && Get(config, "routing") is JsonObject routing && Get(routing, "rules") is JsonArray rules)
        {
            for (var i = rules.Count - 1; i >= 0; i--)
            {
                if (Str(Get(rules[i] as JsonObject, "outboundTag")) == apiTag)
                {
                    rules.RemoveAt(i);
                }
            }
        }
        return removed;
    }

    #endregion Xray

    #region sing-box

    private static readonly HashSet<string> SingboxTop = new(StringComparer.OrdinalIgnoreCase)
    {
        "log", "dns", "inbounds", "outbounds", "endpoints", "route",
    };

    private static readonly HashSet<string> SingboxInbounds = new(StringComparer.OrdinalIgnoreCase)
    {
        "mixed", "socks", "http", "direct",
    };

    // Files an outbound, endpoint or DNS server reads (certificates, keys, ECH configs) and the tor outbound's
    // program and data folder. A rule's process_path matches programs and reads nothing: taken out of an inline
    // rule set, it would leave a rule that matches everything.
    private static bool SingboxFileKey(string key) =>
        (key.EndsWith("_path", StringComparison.OrdinalIgnoreCase) && !Equal(key, "process_path"))
        || Equal(key, "data_directory") || Equal(key, "state_directory");

    /// <summary>Filters a sing-box config in place; returns what was taken out.</summary>
    /// <param name="allowTop">
    /// Keys a reviewed core.json of the subscription's partner lets it keep; only ones of
    /// <see cref="V2pnCoreFragment.AllowableTop"/> count, and the files they name are taken out all the same.
    /// </param>
    public static List<string> FilterSingbox(JsonObject config, IReadOnlyCollection<string>? allowTop = null)
    {
        var removed = new List<string>();
        ValidateKeys(config, ECoreType.sing_box);
        var extra = V2pnCoreFragment.AllowableTop[V2pnCoreFragment.Singbox]
            .Intersect(allowTop ?? [], StringComparer.OrdinalIgnoreCase).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var key in config.Select(p => p.Key).ToList())
        {
            if (extra.Contains(key))
            {
                RemoveKeys(Get(config, key), SingboxFileKey, removed, key);
                continue;
            }
            if (!SingboxTop.Contains(key))
            {
                config.Remove(key);
                removed.Add(key);
            }
        }

        if (Get(config, "log") is JsonObject log)
        {
            foreach (var key in log.Select(p => p.Key).Where(k => !Equal(k, "level") && !Equal(k, "timestamp") && !Equal(k, "disabled")).ToList())
            {
                log.Remove(key);
                removed.Add($"log.{key}");
            }
        }
        else if (RemoveAll(config, "log"))
        {
            removed.Add("log");
        }

        if (Get(config, "inbounds") is JsonArray inbounds)
        {
            for (var i = inbounds.Count - 1; i >= 0; i--)
            {
                if (inbounds[i] is not JsonObject inbound)
                {
                    inbounds.RemoveAt(i);
                    removed.Add("inbound");
                    continue;
                }
                var name = Name(inbound, "type", "inbound");
                if (!SingboxInbounds.Contains(Str(Get(inbound, "type")) ?? string.Empty) || !KeepLocal(inbound, removed, name))
                {
                    inbounds.RemoveAt(i);
                    removed.Add(name);
                    continue;
                }
                // V2pn sets the system proxy itself; an inbound's own TLS reads certificate files.
                foreach (var key in new[] { "set_system_proxy", "tls" })
                {
                    if (RemoveAll(inbound, key))
                    {
                        removed.Add($"{name}: {key}");
                    }
                }
            }
        }
        else if (RemoveAll(config, "inbounds"))
        {
            removed.Add("inbounds");
        }

        if (Get(config, "outbounds") is JsonArray outbounds)
        {
            for (var i = outbounds.Count - 1; i >= 0; i--)
            {
                if (outbounds[i] is not JsonObject outbound)
                {
                    continue;
                }
                // tor runs a program from a path in the config.
                if (Equal(Str(Get(outbound, "type")), "tor"))
                {
                    outbounds.RemoveAt(i);
                    removed.Add(Name(outbound, "type"));
                    continue;
                }
                RemoveKeys(outbound, SingboxFileKey, removed, Name(outbound, "type"));
            }
        }

        // An endpoint also takes connections from its peers; WireGuard stays, but those connections are refused.
        // Tailscale would join this computer to the provider's network.
        var endpointTags = new JsonArray();
        if (Get(config, "endpoints") is JsonArray endpoints)
        {
            for (var i = endpoints.Count - 1; i >= 0; i--)
            {
                if (endpoints[i] is not JsonObject endpoint || !Equal(Str(Get(endpoint, "type")), "wireguard"))
                {
                    removed.Add(endpoints[i] is JsonObject other ? Name(other, "type") : "endpoint");
                    endpoints.RemoveAt(i);
                    continue;
                }
                RemoveKeys(endpoint, SingboxFileKey, removed, Name(endpoint, "type"));
                if (Str(Get(endpoint, "tag")) is { } tag)
                {
                    endpointTags.Add(JsonValue.Create(tag));
                }
            }
        }

        // Local rule sets read files; rules that used them go too, or they would match everything.
        var droppedSets = new HashSet<string>();
        var route = Get(config, "route") as JsonObject;
        if (Get(route, "rule_set") is JsonArray ruleSets)
        {
            for (var i = ruleSets.Count - 1; i >= 0; i--)
            {
                if (ruleSets[i] is JsonObject set && (Equal(Str(Get(set, "type")), "inline") || Equal(Str(Get(set, "type")), "remote")))
                {
                    RemoveKeys(set, SingboxFileKey, removed, $"rule_set {Str(Get(set, "tag"))}");
                    continue;
                }
                var tag = Str(Get(ruleSets[i] as JsonObject, "tag"));
                if (tag != null)
                {
                    droppedSets.Add(tag);
                }
                ruleSets.RemoveAt(i);
                removed.Add($"rule_set {tag}".TrimEnd());
            }
        }
        foreach (var legacy in new[] { "geoip", "geosite" })
        {
            if (Get(route, legacy) is JsonObject db && RemoveAll(db, "path"))
            {
                removed.Add($"route.{legacy}.path");
            }
        }
        if (Get(route, "rules") is JsonArray routeRules)
        {
            DropRulesUsing(routeRules, droppedSets);
        }
        if (endpointTags.Count > 0)
        {
            if (route == null)
            {
                Set(config, "route", route = new JsonObject());
            }
            if (Get(route, "rules") is not JsonArray rules)
            {
                Set(route, "rules", rules = new JsonArray());
            }
            rules.Insert(0, new JsonObject { ["inbound"] = endpointTags, ["action"] = "reject" });
            removed.Add("wireguard: incoming connections");
        }

        if (Get(config, "dns") is JsonObject dns)
        {
            if (Get(dns, "servers") is JsonArray servers)
            {
                foreach (var server in servers.OfType<JsonObject>())
                {
                    RemoveKeys(server, SingboxFileKey, removed, Name(server, "type", "dns"));
                    // A hosts server reads the files it names; without them it reads the system's hosts file.
                    if (Equal(Str(Get(server, "type")), "hosts") && RemoveAll(server, "path"))
                    {
                        removed.Add($"{Name(server, "type", "dns")}: path");
                    }
                }
            }
            if (Get(dns, "rules") is JsonArray dnsRules)
            {
                DropRulesUsing(dnsRules, droppedSets);
            }
        }
        return removed;
    }

    private static void DropRulesUsing(JsonArray rules, HashSet<string> droppedSets)
    {
        if (droppedSets.Count == 0)
        {
            return;
        }
        for (var i = rules.Count - 1; i >= 0; i--)
        {
            if (UsesRuleSet(rules[i], droppedSets))
            {
                rules.RemoveAt(i);
            }
        }
    }

    private static bool UsesRuleSet(JsonNode? node, HashSet<string> sets) => node switch
    {
        JsonObject obj => obj.Any(p => (Equal(p.Key, "rule_set") && Mentions(p.Value, sets)) || (Equal(p.Key, "rules") && UsesRuleSet(p.Value, sets))),
        JsonArray arr => arr.Any(item => UsesRuleSet(item, sets)),
        _ => false,
    };

    private static bool Mentions(JsonNode? value, HashSet<string> sets) => value switch
    {
        JsonArray arr => arr.Any(item => Str(item) is { } s && sets.Contains(s)),
        _ => Str(value) is { } s && sets.Contains(s),
    };

    #endregion sing-box

    #region mihomo

    // Listeners beyond the one V2pn sets, the web panel (downloaded and served), the controller's other
    // doors, port forwards, the system clock, TUN and iptables (V2pn sets its own TUN when it is on).
    private static readonly string[] ClashRemoved =
    [
        "external-ui", "external-ui-url", "external-ui-name", "external-controller-tls", "external-controller-unix",
        "external-controller-pipe", "external-controller-cors", "external-doh-server", "tls", "listeners", "tunnels",
        "ntp", "port", "socks-port", "redir-port", "tproxy-port", "authentication", "skip-auth-prefixes", "iptables",
        "tun", "experimental", "script", "ebpf", "geox-url", "geo-auto-update", "geo-update-interval",
    ];

    /// <summary>
    /// Filters a Clash / mihomo config in place, before V2pn sets its own port, controller and TUN; returns
    /// what was taken out.
    /// </summary>
    public static List<string> FilterClash(YamlMappingNode config)
    {
        var removed = new List<string>();
        // Canonical keys are also required for the caller's overrides of the controller and LAN settings.
        NormalizeClashKeys(config, [.. ClashRemoved, "dns", "rule-providers", "proxy-providers", "rules", "sub-rules",
            "proxy-groups", "mixed-port", "external-controller", "secret", "allow-lan", "bind-address", "log-level", "ipv6", "mode"]);
        foreach (var key in ClashRemoved)
        {
            if (config.Children.Remove(new YamlScalarNode(key)))
            {
                removed.Add(key);
            }
        }

        if (Child(config, "dns") is YamlMappingNode dns)
        {
            NormalizeClashKeys(dns, ["listen"]);
            if (dns.Children.Remove(new YamlScalarNode("listen")))
            {
                removed.Add("dns.listen");
            }
        }

        var droppedRules = FilterProviders(config, "rule-providers", removed);
        var droppedProxies = FilterProviders(config, "proxy-providers", removed);

        if (droppedRules.Count > 0)
        {
            if (Child(config, "rules") is YamlSequenceNode rules)
            {
                DropClashRules(rules, droppedRules);
            }
            if (Child(config, "sub-rules") is YamlMappingNode subRules)
            {
                foreach (var list in subRules.Children.Values.OfType<YamlSequenceNode>())
                {
                    DropClashRules(list, droppedRules);
                }
            }
        }
        if (droppedProxies.Count > 0 && Child(config, "proxy-groups") is YamlSequenceNode groups)
        {
            foreach (var group in groups.Children.OfType<YamlMappingNode>())
            {
                NormalizeClashKeys(group, ["use"]);
                if (Child(group, "use") is YamlSequenceNode use)
                {
                    for (var i = use.Children.Count - 1; i >= 0; i--)
                    {
                        if (use.Children[i] is YamlScalarNode { Value: { } name } && droppedProxies.Contains(name))
                        {
                            use.Children.RemoveAt(i);
                        }
                    }
                }
            }
        }
        return removed;
    }

    /// <summary>
    /// Keep inline data and public HTTPS downloads. Only the filter chooses the local download target.
    /// </summary>
    private static HashSet<string> FilterProviders(YamlMappingNode config, string section, List<string> removed)
    {
        var dropped = new HashSet<string>();
        if (Child(config, section) is not YamlMappingNode providers)
        {
            return dropped;
        }
        foreach (var (keyNode, valueNode) in providers.Children.ToList())
        {
            var name = (keyNode as YamlScalarNode)?.Value ?? string.Empty;
            if (valueNode is not YamlMappingNode provider || name == "<<" || !FilterProvider(provider, section, name, removed))
            {
                providers.Children.Remove(keyNode);
                dropped.Add(name);
                removed.Add($"{section}.{name}");
            }
        }
        return dropped;
    }

    private static void DropClashRules(YamlSequenceNode rules, HashSet<string> dropped)
    {
        for (var i = rules.Children.Count - 1; i >= 0; i--)
        {
            if (rules.Children[i] is YamlScalarNode { Value: { } rule }
                && dropped.Any(name => Regex.IsMatch(rule, $@"RULE-SET\s*,\s*{Regex.Escape(name)}\s*(,|\)|$)", RegexOptions.IgnoreCase)))
            {
                rules.Children.RemoveAt(i);
            }
        }
    }

    private static bool FilterProvider(YamlMappingNode provider, string section, string name, List<string> removed)
    {
        if (!TryNormalizeClashKeys(provider, ["type", "path", "url"]))
        {
            return false;
        }
        var type = (Child(provider, "type") as YamlScalarNode)?.Value;
        if (Equal(type, "inline"))
        {
            // Inline providers only use their payload.
            foreach (var key in new[] { "url", "path" })
            {
                if (provider.Children.Remove(new YamlScalarNode(key)))
                {
                    removed.Add($"{section}.{name}.{key}");
                }
            }
            return true;
        }
        if (!Equal(type, "http") || !PublicHttpsUrl((Child(provider, "url") as YamlScalarNode)?.Value))
        {
            return false;
        }
        var path = (Child(provider, "path") as YamlScalarNode)?.Value;
        var ext = Path.GetExtension(path)?.ToLowerInvariant();
        if (ext is not (".yaml" or ".yml" or ".txt" or ".mrs" or ".list"))
        {
            ext = ".yaml";
        }
        var safePath = $"./providers/v2pn-{section}-{Hash(name)}{ext}";
        provider.Children[new YamlScalarNode("path")] = new YamlScalarNode(safePath);
        if (path != safePath)
        {
            removed.Add($"{section}.{name}.path");
        }
        return true;
    }

    private static readonly System.Net.IPNetwork[] NonPublicIPv4 =
    [
        System.Net.IPNetwork.Parse("0.0.0.0/8"), System.Net.IPNetwork.Parse("10.0.0.0/8"), System.Net.IPNetwork.Parse("192.0.0.0/24"),
        System.Net.IPNetwork.Parse("100.64.0.0/10"), System.Net.IPNetwork.Parse("127.0.0.0/8"),
        System.Net.IPNetwork.Parse("169.254.0.0/16"), System.Net.IPNetwork.Parse("172.16.0.0/12"),
        System.Net.IPNetwork.Parse("192.0.2.0/24"), System.Net.IPNetwork.Parse("192.168.0.0/16"),
        System.Net.IPNetwork.Parse("198.18.0.0/15"), System.Net.IPNetwork.Parse("198.51.100.0/24"),
        System.Net.IPNetwork.Parse("203.0.113.0/24"), System.Net.IPNetwork.Parse("224.0.0.0/3"),
    ];

    // Inside 2000::/3 but not public: documentation, and 6to4, which carries any IPv4 address inside.
    private static readonly System.Net.IPNetwork[] NonPublicIPv6 =
    [
        System.Net.IPNetwork.Parse("2001:db8::/32"), System.Net.IPNetwork.Parse("2002::/16"),
    ];

    private static bool PublicHttpsUrl(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps
            || !uri.IsWellFormedOriginalString() || uri.UserInfo.Length != 0)
        {
            return false;
        }
        var host = uri.IdnHost.TrimEnd('.');
        if (IPAddress.TryParse(host, out var address))
        {
            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }
            return address.AddressFamily == AddressFamily.InterNetwork
                ? !NonPublicIPv4.Any(net => net.Contains(address))
                : (address.GetAddressBytes()[0] & 0xe0) == 0x20 && !address.IsIPv6Teredo && !NonPublicIPv6.Any(net => net.Contains(address));
        }
        // A last label that starts with a digit is no real TLD: "0177.0.0.1" or "127.1" may still be read as
        // an address by the system resolver mihomo dials through.
        return uri.HostNameType == UriHostNameType.Dns && host.Contains('.') && char.IsAsciiLetter(host[(host.LastIndexOf('.') + 1)..].FirstOrDefault())
            && !host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            && !host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            && !Equal(host, "home.arpa") && !host.EndsWith(".home.arpa", StringComparison.OrdinalIgnoreCase);
    }

    private static void NormalizeClashKeys(YamlMappingNode map, string[] fields)
    {
        if (!TryNormalizeClashKeys(map, fields))
        {
            throw new InvalidDataException("Ambiguous Clash configuration keys after normalization.");
        }
    }

    private static bool TryNormalizeClashKeys(YamlMappingNode map, string[] fields)
    {
        foreach (var (keyNode, value) in map.Children.ToList())
        {
            if (keyNode is not YamlScalarNode { Value: { } key } || key == "<<")
            {
                return false;
            }
            var normalized = key.Replace('_', '-').ToLowerInvariant();
            if (key != normalized && fields.Contains(normalized))
            {
                if (!map.Children.TryAdd(new YamlScalarNode(normalized), value))
                {
                    return false;
                }
                map.Children.Remove(keyNode);
            }
        }
        return true;
    }

    private static YamlNode? Child(YamlMappingNode map, string key) =>
        map.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12].ToLowerInvariant();

    #endregion mihomo

    #region Shared

    private static bool Equal(string? value, string key) => string.Equals(value, key, StringComparison.OrdinalIgnoreCase);

    private static JsonNode? Get(JsonObject? obj, string key) =>
        obj == null ? null : obj.TryGetPropertyValue(key, out var value) ? value : obj.FirstOrDefault(p => Equal(p.Key, key)).Value;

    private static bool RemoveAll(JsonObject obj, string key)
    {
        var matches = obj.Where(p => Equal(p.Key, key)).Select(p => p.Key).ToList();
        foreach (var match in matches)
        {
            obj.Remove(match);
        }
        return matches.Count > 0;
    }

    private static void Set(JsonObject obj, string key, JsonNode value)
    {
        RemoveAll(obj, key);
        obj[key] = value;
    }

    private static void ValidateKeys(JsonObject root, ECoreType? wholeCore = null)
    {
        try
        {
            var dns = Get(root, "dns") as JsonObject;
            var hosts = wholeCore == ECoreType.Xray ? Get(dns, "hosts") : null;
            var servers = wholeCore == ECoreType.sing_box ? Get(dns, "servers") as JsonArray : null;
            Visit(root);

            void Visit(JsonNode? node)
            {
                if (node is JsonArray array)
                {
                    foreach (var item in array)
                    {
                        Visit(item);
                    }
                }
                else if (node is JsonObject obj)
                {
                    var dataMap = obj == hosts || (servers != null && obj.Parent is JsonObject server
                        && server.Parent == servers && obj == Get(server, "predefined") && Equal(Str(Get(server, "type")), "hosts"));
                    var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var (key, value) in obj)
                    {
                        if (!dataMap && !key.All(char.IsAscii))
                        {
                            throw new JsonException($"Non-ASCII configuration key: {key}");
                        }
                        if (!names.Add(key))
                        {
                            throw new JsonException($"Duplicate configuration key: {key}");
                        }
                        Visit(value);
                    }
                }
            }
        }
        catch (ArgumentException ex)
        {
            // JsonObject materializes its dictionary lazily and rejects identical keys before enumeration.
            throw new JsonException($"Duplicate configuration key: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Keeps a listener on this computer: a loopback address stays, a missing or other address becomes
    /// 127.0.0.1 (the cores listen on every interface without one). A socket path or a host name: false.
    /// </summary>
    private static bool KeepLocal(JsonObject listener, List<string> removed, string name)
    {
        var listen = Get(listener, "listen");
        if (listen is null)
        {
            Set(listener, "listen", Global.Loopback);
            removed.Add($"{name}: listen on every interface");
            return true;
        }
        var text = Str(listen);
        if (text is null)
        {
            return false;
        }
        if (text.Equals("localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        if (IPAddress.TryParse(text.Trim('[', ']'), out var ip))
        {
            if (!IPAddress.IsLoopback(ip))
            {
                Set(listener, "listen", Global.Loopback);
                removed.Add($"{name}: listen {text}");
            }
            return true;
        }
        return false;
    }

    private static void RemoveKeys(JsonNode? node, Func<string, bool> match, List<string> removed, string name)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, value) in obj.ToList())
                {
                    if (match(key))
                    {
                        obj.Remove(key);
                        removed.Add($"{name}: {key}");
                    }
                    else
                    {
                        RemoveKeys(value, match, removed, name);
                    }
                }
                break;

            case JsonArray arr:
                foreach (var item in arr)
                {
                    RemoveKeys(item, match, removed, name);
                }
                break;
        }
    }

    private static string Name(JsonObject item, string kindKey, string? fallback = null)
    {
        var tag = Str(Get(item, "tag"));
        var kind = Str(Get(item, kindKey)) ?? fallback ?? "?";
        return tag != null ? $"{kind} {tag}" : kind;
    }

    private static string? Str(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    #endregion Shared
}

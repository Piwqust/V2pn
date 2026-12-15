namespace ServiceLib.Services.CoreConfig;

public partial class CoreConfigV2rayService
{
    private void GenRouting()
    {
        try
        {
            if (context.IsTunEnabled)
            {
                var tunRules = JsonUtils.Deserialize<List<RulesItem4Ray>>(EmbedUtils.GetEmbedText(Global.V2raySampleTunRules));
                if (tunRules != null)
                {
                    _coreConfig.routing.rules.AddRange(tunRules);
                }
                var lstDirectExe = BuildRoutingDirectExe();
                if (lstDirectExe.Count > 0)
                {
                    _coreConfig.routing.rules.Add(new()
                    {
                        port = "53",
                        process = lstDirectExe,
                        outboundTag = Global.DnsOutboundTag,
                    });
                    _coreConfig.routing.rules.Add(new()
                    {
                        process = lstDirectExe,
                        outboundTag = Global.DirectTag,
                    });
                }
                _coreConfig.routing.rules.Add(new()
                {
                    inboundTag = ["tun"],
                    port = "53",
                    outboundTag = Global.DnsOutboundTag,
                });
            }
            if (_coreConfig.routing?.rules != null)
            {
                _coreConfig.routing.domainStrategy = _config.RoutingBasicItem.DomainStrategy;

                var routing = context.RoutingItem;
                var provider = context.V2pnProviderRouting;
                // V2pn: the connected partner's core.json rules go after the person's own rules (pinned programs
                // included), right before the routing's catch-all default, so the person's choices always win.
                var partnerRules = BuildV2pnPartnerRules();
                void AddPartnerRules()
                {
                    foreach (var rule in partnerRules)
                    {
                        GenRoutingUserRule(JsonUtils.Deserialize<RulesItem4Ray>(JsonUtils.Serialize(rule)));
                    }
                    partnerRules = [];
                }
                if (routing != null)
                {
                    if (routing.DomainStrategy.IsNotEmpty())
                    {
                        _coreConfig.routing.domainStrategy = routing.DomainStrategy;
                    }
                    var rules = JsonUtils.Deserialize<List<RulesItem>>(routing.RuleSet);
                    foreach (var item in rules)
                    {
                        if (!item.Enabled)
                        {
                            continue;
                        }
                        // V2pn: programs that always go directly are for VPN mode only, and only for the core that
                        // runs the tunnel (Xray behind sing-box's tunnel sees sing-box as the program).
                        if (!context.IsTunEnabled && V2pnPresetRules.IsAppRule(item))
                        {
                            continue;
                        }
                        // V2pn: with the provider's rules chosen for this subscription, only the person's pins and
                        // programs stay of their rule set; the provider's rules take the place of the rest.
                        if (provider != null && !V2pnPresetRules.IsAppRule(item) && item.Id?.StartsWith("v2pn-pin-", StringComparison.Ordinal) != true)
                        {
                            continue;
                        }
                        if (V2pnPartnerRoutes.IsCatchAll(item))
                        {
                            AddPartnerRules();
                        }

                        if (item.RuleType == ERuleType.DNS)
                        {
                            continue;
                        }

                        var item2 = JsonUtils.Deserialize<RulesItem4Ray>(JsonUtils.Serialize(item));
                        GenRoutingUserRule(item2);
                    }
                }
                if (provider != null)
                {
                    if (provider.DomainStrategy.IsNotEmpty())
                    {
                        _coreConfig.routing.domainStrategy = provider.DomainStrategy;
                    }
                    // As the provider wrote them: one rule's domains and addresses together, not split as V2pn's are.
                    _coreConfig.routing.rules.AddRange(provider.Rules.Select(JsonUtils.DeepCopy));
                }
                AddPartnerRules();
                var balancerTagList = _coreConfig.routing.balancers
                    ?.Select(p => p.tag)
                    .ToList() ?? [];
                if (balancerTagList.Count > 0)
                {
                    foreach (var rulesItem in _coreConfig.routing.rules.Where(r => balancerTagList.Contains(r.outboundTag + Global.BalancerTagSuffix)))
                    {
                        rulesItem.balancerTag = rulesItem.outboundTag + Global.BalancerTagSuffix;
                        rulesItem.outboundTag = null;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private void GenRoutingUserRule(RulesItem4Ray? userRule)
    {
        try
        {
            if (userRule == null)
            {
                return;
            }
            userRule.outboundTag = GenRoutingUserRuleOutbound(userRule.outboundTag ?? Global.ProxyTag);

            userRule.port = userRule.port.NullIfEmpty();
            userRule.network = userRule.network.NullIfEmpty();
            userRule.domain = userRule.domain.NullIfEmpty();
            userRule.ip = userRule.ip.NullIfEmpty();
            userRule.protocol = userRule.protocol.NullIfEmpty();
            userRule.inboundTag = userRule.inboundTag.NullIfEmpty();
            userRule.process = userRule.process.NullIfEmpty();

            var hasDomainIpOrProcess = userRule.domain?.Count > 0
                || userRule.ip?.Count > 0
                || userRule.process?.Count > 0;
            if (hasDomainIpOrProcess)
            {
                var it = JsonUtils.DeepCopy(userRule);
                if (it.domain?.Count > 0)
                {
                    for (var k = it.domain.Count - 1; k >= 0; k--)
                    {
                        if (it.domain[k].StartsWith('#'))
                        {
                            it.domain.RemoveAt(k);
                            continue;
                        }
                        it.domain[k] = it.domain[k].Replace(Global.RoutingRuleComma, ",");
                    }
                    if (it.domain.Count == 0)
                    {
                        it.domain = null;
                    }
                }
                _coreConfig.routing.rules.Add(it);
            }
            else if (userRule.port.IsNotEmpty()
                || userRule.protocol?.Count > 0
                || userRule.inboundTag?.Count > 0
                || userRule.network != null
                )
            {
                var it = JsonUtils.DeepCopy(userRule);

                _coreConfig.routing.rules.Add(it);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
        }
    }

    private string GenRoutingUserRuleOutbound(string outboundTag)
    {
        if (Global.OutboundTags.Contains(outboundTag) || IsV2pnPartnerTag(outboundTag))
        {
            return outboundTag;
        }

        var node = context.AllProxiesMap.GetValueOrDefault($"remark:{outboundTag}");

        if (node == null
            || (!Global.XraySupportConfigType.Contains(node.ConfigType)
            && !node.ConfigType.IsGroupType()
            && node.ConfigType is not EConfigType.Outbound))
        {
            return Global.ProxyTag;
        }

        var tag = $"{node.IndexId}-{Global.ProxyTag}-{node.Remarks}";
        if (_coreConfig.outbounds.Any(p => p.tag.StartsWith(tag)))
        {
            return tag;
        }

        var service = new CoreConfigV2rayService(context with { Node = node, });
        var proxyOutbounds = service.BuildAllProxyOutbounds(tag);
        _coreConfig.outbounds.AddRange(proxyOutbounds);
        if (proxyOutbounds.Count(n => n.tag.StartsWith(tag)) > 1)
        {
            var multipleLoad = service.FindFirstPolicyGroupMultipleLoad() ?? EMultipleLoad.LeastPing;
            GenObservatory(multipleLoad, tag);
            GenBalancer(multipleLoad, tag);
        }

        return tag;
    }

    private RulesItem4Ray BuildFinalRule(bool useRoutingFinal = true)
    {
        var finalOutboundTag = useRoutingFinal
            ? RoutingRuleUtils.GetFinalOutboundTag(context.RoutingItem)
            : Global.ProxyTag;
        var outboundTag = finalOutboundTag == Global.BlockTag
            ? Global.BlockTag
            : GenRoutingUserRuleOutbound(finalOutboundTag);

        var finalRule = new RulesItem4Ray()
        {
            network = "tcp,udp",
            outboundTag = outboundTag,
        };
        var balancer =
            _coreConfig?.routing?.balancers?.FirstOrDefault(b => b.tag == outboundTag + Global.BalancerTagSuffix, null);
        var domainStrategy = _coreConfig.routing?.domainStrategy ?? Global.AsIs;
        if (balancer is not null)
        {
            finalRule.outboundTag = null;
            finalRule.balancerTag = balancer.tag;
        }
        if (domainStrategy == Global.IPIfNonMatch)
        {
            finalRule.network = null;
            finalRule.ip = ["0.0.0.0/0", "::/0"];
        }
        return finalRule;
    }

    private List<string> BuildRoutingDirectExe()
    {
        var directExeSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var allCoreInfo = CoreInfoManager.Instance.GetCoreInfo();

        foreach (var coreConfig in allCoreInfo)
        {
            if (!context.ProtectCoreTypeList.Contains(coreConfig.CoreType))
            {
                continue;
            }
            if (coreConfig.CoreType == ECoreType.v2rayN)
            {
                continue;
            }
            if (coreConfig.CoreExes == null)
            {
                continue;
            }
            if (coreConfig.CoreType == ECoreType.Xray)
            {
                directExeSet.Add("xray/");
                continue;
            }
            foreach (var baseExeName in coreConfig.CoreExes)
            {
                //directExeSet.Add(Utils.GetExeName(baseExeName));
                var exePath = CoreInfoManager.Instance.GetCoreExecFile(coreConfig, out _);
                if (!exePath.IsNullOrEmpty())
                {
                    directExeSet.Add(exePath);
                }
            }
        }
        //directExeSet.Add("xray/");
        directExeSet.Add("self/");

        return directExeSet.ToList();
    }
}

using YamlDotNet.RepresentationModel;

namespace ServiceLib.Services.CoreConfig;

/// <summary>
/// Core configuration file processing class.
/// The TUN state is taken as a snapshot so the generated config always agrees
/// with the launch elevation decision (see CoreManager.ShouldRunAsSudo).
/// </summary>
public class CoreConfigClashService(Config config, bool isTunEnabled)
{
    private static readonly string _tag = "CoreConfigClashService";

    public async Task<RetResult> GenerateClientCustomConfig(ProfileItem node, string? fileName)
    {
        var ret = new RetResult();
        if (node == null || fileName is null)
        {
            ret.Msg = ResUI.CheckServerSettings;
            return ret;
        }

        ret.Msg = ResUI.InitialConfiguration;

        try
        {
            if (node == null)
            {
                ret.Msg = ResUI.CheckServerSettings;
                return ret;
            }

            if (File.Exists(fileName))
            {
                File.Delete(fileName);
            }

            var addressFileName = node.Address;
            if (addressFileName.IsNullOrEmpty())
            {
                ret.Msg = ResUI.FailedGetDefaultConfiguration;
                return ret;
            }
            if (!File.Exists(addressFileName))
            {
                addressFileName = Path.Combine(Utils.GetConfigPath(), addressFileName);
            }
            if (!File.Exists(addressFileName))
            {
                ret.Msg = ResUI.FailedReadConfiguration + "1";
                return ret;
            }

            var tagYamlStr1 = "!<str>";
            var tagYamlStr2 = "__strn__";
            var tagYamlStr3 = "!!str";
            var txtFile = await File.ReadAllTextAsync(addressFileName);
            txtFile = txtFile.Replace(tagYamlStr1, tagYamlStr2);

            //YAML anchors
            if (txtFile.Contains("<<:") && txtFile.Contains('*') && txtFile.Contains('&'))
            {
                txtFile = YamlUtils.PreprocessYaml(txtFile) ?? "";
            }

            var fileContent = YamlUtils.FromYaml(txtFile);
            if (fileContent == null || fileContent.Children.Count == 0)
            {
                ret.Msg = ResUI.FailedConversionConfiguration;
                return ret;
            }

            // V2pn: a config that came with a subscription loses what a subscription may not set, before V2pn
            // sets its own port, controller and TUN below.
            if (V2pnCoreConfigFilter.FromSubscription(node))
            {
                CoreConfigHandler.NoteFiltered(node, V2pnCoreConfigFilter.FilterClash(fileContent));
            }

            //mixed-port
            //fileContent["mixed-port"] = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
            fileContent.Children[new YamlScalarNode("mixed-port")] = new YamlScalarNode(AppManager.Instance.GetLocalPort(EInboundProtocol.socks).ToString());
            //log-level
            //fileContent["log-level"] = GetLogLevel(config.CoreBasicItem.Loglevel);
            fileContent.Children[new YamlScalarNode("log-level")] = new YamlScalarNode(GetLogLevel(config.CoreBasicItem.Loglevel));

            //external-controller
            //fileContent["external-controller"] = $"{Global.Loopback}:{AppManager.Instance.StatePort2}";
            fileContent.Children[new YamlScalarNode("external-controller")] = new YamlScalarNode($"{Global.Loopback}:{AppManager.Instance.StatePort2}");
            //fileContent.Remove("secret");
            fileContent.Children[new YamlScalarNode("secret")] = new YamlScalarNode(V2pnLocalApi.Secret);
            var inbound = config.Inbound.First();
            var shared = inbound.AllowLANConn && !inbound.NewPort4LAN && config.UiItem?.V2pnTrustedLan == null;
            fileContent.Children["allow-lan"] = new YamlScalarNode(shared ? "true" : "false");
            if (shared)
            {
                fileContent.Children["bind-address"] = new YamlScalarNode("*");
            }

            //ipv6
            //fileContent["ipv6"] = config.ClashUIItem.EnableIPv6;
            fileContent.Children[new YamlScalarNode("ipv6")] = new YamlScalarNode(config.ClashUIItem.EnableIPv6.ToString().ToLowerInvariant());

            //mode
            //fileContent.TryAdd("mode", nameof(ERuleMode.Rule));
            fileContent.Children.TryAdd(new YamlScalarNode("mode"), new YamlScalarNode(nameof(ERuleMode.Rule)));

            //enable tun mode
            if (isTunEnabled)
            {
                var tun = EmbedUtils.GetEmbedText(Global.ClashTunYaml);
                if (tun.IsNotEmpty())
                {
                    var tunContent = YamlUtils.FromYaml(tun);
                    if (tunContent != null)
                    {
                        //fileContent["tun"] = tunContent["tun"];
                        fileContent.Children[new YamlScalarNode("tun")] = tunContent.Children[new YamlScalarNode("tun")];
                    }
                }
            }

            //Mixin
            try
            {
                await MixinContent(fileContent, node);
            }
            catch (Exception ex)
            {
                Logging.SaveLog($"{_tag}-Mixin", ex);
            }

            // A separate LAN port must never expose the default, unauthenticated mixed port as well.
            if (inbound.AllowLANConn && inbound.NewPort4LAN)
            {
                AddLanListener(fileContent, inbound, V2pnLan.Listener(config.UiItem));
            }
            if (config.UiItem?.V2pnTrustedLan != null)
            {
                fileContent.Children["allow-lan"] = new YamlScalarNode("false");
                fileContent.Children["bind-address"] = new YamlScalarNode(Global.Loopback);
            }

            //// Mihomo parses plain values such as 815458e4 as floats, so quote REALITY short IDs.
            //var originalRealityShortIds = new List<(Dictionary<object, object> RealityOptions, string ShortId)>();
            //if (fileContent.GetValueOrDefault("proxies") is List<object> proxies)
            //{
            //    foreach (var proxy in proxies.OfType<Dictionary<object, object>>())
            //    {
            //        if (proxy.GetValueOrDefault("reality-opts") is Dictionary<object, object> realityOptions
            //            && realityOptions.GetValueOrDefault("short-id") is string shortId
            //            && !shortId.StartsWith(tagYamlStr2, StringComparison.Ordinal))
            //        {
            //            originalRealityShortIds.Add((realityOptions, shortId));
            //            realityOptions["short-id"] = new YamlScalarNode(shortId) { Style = ScalarStyle.DoubleQuoted };
            //        }
            //    }
            //}

            var txtFileNew = YamlUtils.ToYaml(fileContent).Replace(tagYamlStr2, tagYamlStr3);
            //foreach (var (realityOptions, shortId) in originalRealityShortIds)
            //{
            //    realityOptions["short-id"] = shortId;
            //}
            if (string.IsNullOrWhiteSpace(txtFileNew))
            {
                ret.Msg = ResUI.FailedConversionConfiguration;
                return ret;
            }
            await File.WriteAllTextAsync(fileName, txtFileNew);
            //check again
            if (!File.Exists(fileName))
            {
                ret.Msg = ResUI.FailedReadConfiguration + "2";
                return ret;
            }

            ret.Msg = string.Format(ResUI.SuccessfulConfiguration, $"{node.GetSummary()}");
            ret.Success = true;
            return ret;
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            // The LAN listener's own checks say what to correct; anything else keeps the general words.
            ret.Msg = ex is InvalidDataException ? ex.Message : ResUI.FailedGenDefaultConfiguration;
            return ret;
        }
    }

    internal static void AddLanListener(YamlMappingNode yaml, InItem inbound, string listen = "0.0.0.0")
    {
        var port = inbound.LocalPort + (int)EInboundProtocol.socks3;
        if (V2pnLan.HalfCredentials(inbound))
        {
            throw new InvalidDataException(V2pnLan.HalfCredentialsMessage);
        }
        if (inbound.LocalPort <= 0 || port >= Global.MaxPort)
        {
            throw new InvalidDataException(ResUI.CheckServerSettings);
        }

        // Preserve independent listeners in a local profile. Do not silently replace a listener of the same name.
        // "listeners:" with nothing after it is an empty list, as mihomo reads it.
        if (!yaml.Children.TryGetValue("listeners", out var node) || node is YamlScalarNode { Value: null or "" or "~" or "null" })
        {
            node = new YamlSequenceNode();
            yaml.Children["listeners"] = node;
        }
        if (node is not YamlSequenceNode listeners || listeners.Children.OfType<YamlMappingNode>()
            .Any(item => item.Children.TryGetValue("name", out var name) && name.ToString() == "v2pn-lan"))
        {
            throw new InvalidDataException(ResUI.CheckServerSettings);
        }
        yaml.Children["allow-lan"] = new YamlScalarNode("false");
        yaml.Children["bind-address"] = new YamlScalarNode(Global.Loopback);
        var lan = new YamlMappingNode
        {
            { "name", "v2pn-lan" }, { "type", "mixed" }, { "listen", listen },
            { "port", port.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            { "udp", inbound.UdpEnabled ? "true" : "false" }
        };
        if (inbound.User.IsNotEmpty())
        {
            static YamlScalarNode Quoted(string text) => new(text) { Style = YamlDotNet.Core.ScalarStyle.DoubleQuoted };
            var user = new YamlMappingNode { { "username", Quoted(inbound.User) }, { "password", Quoted(inbound.Pass) } };
            lan.Add("users", new YamlSequenceNode(user));
        }
        listeners.Add(lan);
    }

    private async Task MixinContent(YamlMappingNode fileContent, ProfileItem node)
    {
        if (!config.ClashUIItem.EnableMixinContent)
        {
            return;
        }

        var path = Utils.GetConfigPath(Global.ClashMixinConfigFileName);
        if (!File.Exists(path))
        {
            var mixin = EmbedUtils.GetEmbedText(Global.ClashMixinYaml);
            await File.AppendAllTextAsync(path, mixin);
        }

        var txtFile = await File.ReadAllTextAsync(Utils.GetConfigPath(Global.ClashMixinConfigFileName));

        var mixinContent = YamlUtils.FromYaml(txtFile);
        if (mixinContent == null)
        {
            return;
        }
        foreach (var (keyNode, valueNode) in mixinContent.Children)
        {
            if (keyNode is not YamlScalarNode scalarKey)
            {
                continue;
            }
            var key = scalarKey.Value ?? "";
            if (!isTunEnabled && key == "tun")
            {
                continue;
            }

            if (key.StartsWith("prepend-")
                || key.StartsWith("append-")
                || key.StartsWith("removed-"))
            {
                ModifyContentMerge(fileContent, key, valueNode);
            }
            else
            {
                fileContent.Children[keyNode] = valueNode;
            }
        }
        return;
    }

    private void ModifyContentMerge(YamlMappingNode fileContent, YamlNode keyNode, YamlNode valueNode)
    {
        if (keyNode is not YamlScalarNode { Value: string key })
        {
            return;
        }

        var blPrepend = false;
        var blRemoved = false;
        string realKey;

        if (key.StartsWith("prepend-"))
        {
            blPrepend = true;
            realKey = key["prepend-".Length..];
        }
        else if (key.StartsWith("append-"))
        {
            realKey = key["append-".Length..];
        }
        else if (key.StartsWith("removed-"))
        {
            blRemoved = true;
            realKey = key["removed-".Length..];
        }
        else
        {
            return;
        }

        var targetKeyNode = new YamlScalarNode(realKey);

        if (!blRemoved && fileContent.Children.TryAdd(targetKeyNode, valueNode))
        {
            return;
        }

        if (!fileContent.Children.TryGetValue(targetKeyNode, out var existingNode) ||
            existingNode is not YamlSequenceNode lstOri ||
            valueNode is not YamlSequenceNode lstValue)
        {
            return;
        }

        if (blRemoved)
        {
            var removePrefixes = lstValue.Children
                .OfType<YamlScalarNode>()
                .Select(s => s.Value)
                .Where(v => !string.IsNullOrEmpty(v))
                .ToList();

            for (var i = lstOri.Children.Count - 1; i >= 0; i--)
            {
                if (lstOri.Children[i] is YamlScalarNode { Value: not null } itemScalar)
                {
                    if (removePrefixes.Any(prefix => itemScalar.Value.StartsWith(prefix!)))
                    {
                        lstOri.Children.RemoveAt(i);
                    }
                }
            }
            return;
        }

        if (blPrepend)
        {
            // Insert in reverse order to maintain original sequence at index 0
            for (var i = lstValue.Children.Count - 1; i >= 0; i--)
            {
                lstOri.Children.Insert(0, lstValue.Children[i]);
            }
        }
        else
        {
            foreach (var item in lstValue.Children)
            {
                lstOri.Children.Add(item);
            }
        }
    }

    private string GetLogLevel(string level)
    {
        if (level == "none")
        {
            return "silent";
        }
        else
        {
            return level;
        }
    }
}

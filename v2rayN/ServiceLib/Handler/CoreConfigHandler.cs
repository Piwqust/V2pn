namespace ServiceLib.Handler;

/// <summary>
/// Core configuration file processing class
/// </summary>
public static class CoreConfigHandler
{
    private static readonly string _tag = "CoreConfigHandler";

    public static async Task<RetResult> GenerateClientConfig(CoreConfigContext context, string? fileName)
    {
        var config = ConfigTextHandler.Config;
        var result = new RetResult();
        var node = context.Node;

        if (node.ConfigType == EConfigType.Custom)
        {
            result = node.CoreType switch
            {
                ECoreType.mihomo => await new CoreConfigClashService(config, context.IsTunEnabled).GenerateClientCustomConfig(node, fileName),
                _ => await GenerateClientCustomConfig(node, fileName)
            };
        }
        else if (context.RunCoreType == ECoreType.sing_box)
        {
            result = new CoreConfigSingboxService(context).GenerateClientConfigContent();
        }
        else
        {
            result = new CoreConfigV2rayService(context).GenerateClientConfigContent();
        }
        if (result.Success != true)
        {
            return result;
        }
        if (fileName.IsNotEmpty() && result.Data != null)
        {
            await File.WriteAllTextAsync(fileName, result.Data.ToString());
        }

        if (context.AppConfig?.UiItem?.V2pnTrustedLan != null && fileName.IsNotEmpty() &&
            context.AppConfig.Inbound?.FirstOrDefault()?.AllowLANConn == true &&
            !V2pnLan.LoopbackOnly(await File.ReadAllTextAsync(fileName), context.RunCoreType))
        {
            result.Success = false;
            result.Msg = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
                ? "Ограничение LAN требует локальных слушателей ядра. Проверьте конфигурацию сервера."
                : "Restricted LAN requires loopback core listeners. Check the server configuration.";
        }
        return result;
    }

    private static async Task<RetResult> GenerateClientCustomConfig(ProfileItem node, string? fileName)
    {
        var ret = new RetResult();
        try
        {
            if (node == null || fileName is null)
            {
                ret.Msg = ResUI.CheckServerSettings;
                return ret;
            }

            if (File.Exists(fileName))
            {
                File.SetAttributes(fileName, FileAttributes.Normal); //If the file has a read-only attribute, direct deletion will fail
                File.Delete(fileName);
            }

            var addressFileName = node.Address;
            if (!File.Exists(addressFileName))
            {
                addressFileName = Utils.GetConfigPath(addressFileName);
            }
            if (!File.Exists(addressFileName))
            {
                var message = $"{ResUI.FailedReadConfiguration}: {addressFileName}";
                Logging.SaveLog($"{_tag}: {message}");
                ret.Msg = message;
                return ret;
            }
            // V2pn: a whole config that came with a subscription runs only after V2pnCoreConfigFilter.
            if (V2pnCoreConfigFilter.FromSubscription(node))
            {
                var removed = new List<string>();
                var allowTop = (await V2pnPartnerTraffics.SnapshotAsync()).GetValueOrDefault(node.Subid)?.CoreFor(node.CoreType ?? ECoreType.Xray)?.AllowTop;
                var filtered = V2pnCoreConfigFilter.FilterWhole(node.CoreType, await File.ReadAllTextAsync(addressFileName), removed, allowTop);
                if (filtered == null)
                {
                    ret.Msg = string.Format(ResUI.MsgV2pnSubConfigRefused, node.CoreType);
                    return ret;
                }
                NoteFiltered(node, removed);
                await File.WriteAllTextAsync(fileName, filtered);
                ret.Msg = string.Format(ResUI.SuccessfulConfiguration, "");
                ret.Success = true;
                return ret;
            }
            File.Copy(addressFileName, fileName);
            File.SetAttributes(fileName, FileAttributes.Normal); //Copy will keep the attributes of addressFileName, so we need to add write permissions to fileName just in case of addressFileName is a read-only file.

            //check again
            if (!File.Exists(fileName))
            {
                var message = $"{ResUI.FailedReadConfiguration}: {fileName}";
                Logging.SaveLog($"{_tag}: {message}");
                ret.Msg = message;
                return ret;
            }

            ret.Msg = string.Format(ResUI.SuccessfulConfiguration, "");
            ret.Success = true;
            return await Task.FromResult(ret);
        }
        catch (Exception ex)
        {
            Logging.SaveLog(_tag, ex);
            ret.Msg = ResUI.FailedGenDefaultConfiguration;
            return ret;
        }
    }

    /// <summary>V2pn: says in the log panel what the filter took out of a subscription's config.</summary>
    public static void NoteFiltered(ProfileItem node, List<string> removed)
    {
        if (removed.Count == 0)
        {
            return;
        }
        var text = string.Format(ResUI.MsgV2pnSubConfigFiltered, string.Join(", ", removed.Distinct()));
        Logging.SaveLog($"{_tag}: {node.Remarks}: {text}");
        NoticeManager.Instance.SendMessage(text);
    }

    public static async Task<RetResult> GenerateClientSpeedtestConfig(Config config, string fileName, List<ServerTestItem> selecteds, ECoreType coreType)
    {
        var result = new RetResult();
        var dummyNode = new ProfileItem
        {
            CoreType = coreType
        };
        var builderResult = await CoreConfigContextBuilder.Build(config, dummyNode);
        var context = builderResult.Context;
        foreach (var testItem in selecteds)
        {
            var node = testItem.Profile;
            var (actNode, _) = await CoreConfigContextBuilder.ResolveNodeAsync(context, node, true);
            if (node.IndexId == actNode.IndexId)
            {
                continue;
            }
            context.ServerTestItemMap[node.IndexId] = actNode.IndexId;
        }
        if (coreType == ECoreType.sing_box)
        {
            result = new CoreConfigSingboxService(context).GenerateClientSpeedtestConfig(selecteds);
        }
        else if (coreType == ECoreType.Xray)
        {
            result = new CoreConfigV2rayService(context).GenerateClientSpeedtestConfig(selecteds);
        }
        if (result.Success != true)
        {
            return result;
        }
        await File.WriteAllTextAsync(fileName, result.Data.ToString());
        return result;
    }

    public static async Task<RetResult> GenerateClientSpeedtestConfig(Config config, CoreConfigContext context, ServerTestItem testItem, string fileName)
    {
        var result = new RetResult();
        var initPort = AppManager.Instance.GetLocalPort(EInboundProtocol.speedtest);
        var port = Utils.GetFreePort(initPort + testItem.QueueNum);
        testItem.Port = port;

        if (context.RunCoreType == ECoreType.sing_box)
        {
            result = new CoreConfigSingboxService(context).GenerateClientSpeedtestConfig(port);
        }
        else
        {
            result = new CoreConfigV2rayService(context).GenerateClientSpeedtestConfig(port);
        }
        if (result.Success != true)
        {
            return result;
        }

        await File.WriteAllTextAsync(fileName, result.Data.ToString());
        return result;
    }
}

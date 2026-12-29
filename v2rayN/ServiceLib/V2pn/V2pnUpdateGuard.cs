namespace ServiceLib;

/// <summary>The app keeps serving traffic until the updater has tested the staged package and the active profile.</summary>
internal static class V2pnUpdateGuard
{
    internal static V2pnUpdatePlan Capture()
    {
        var config = ConfigTextHandler.Config;
        var active = !V2pnConnection.IsOff(config);
        var inbound = config.Inbound.FirstOrDefault();
        var live = CoreManager.Instance.ActiveMainPid;
        var path = Path.Combine(Utils.StartupPath(), "binConfigs", Global.CoreConfigFileName);
        if (!Path.TrimEndingDirectorySeparator(Utils.StartupPath()).Equals(
                Path.TrimEndingDirectorySeparator(Utils.GetBaseDirectory()), StringComparison.OrdinalIgnoreCase)
            || active != live.HasValue || CoreManager.Instance.ActiveHelperPid != null
            || active && (V2pnCoreWatch.State != EV2pnCoreState.Running || config.TunModeItem.EnableTun ||
                AppManager.Instance.RunningCoreType != ECoreType.Xray || !File.Exists(path) || inbound == null ||
                string.IsNullOrEmpty(config.IndexId) || config.SystemProxyItem.SysProxyType == ESysProxyType.Pac ||
                inbound.AllowLANConn && (inbound.NewPort4LAN || config.UiItem.V2pnTrustedLan != null)))
        {
            throw new InvalidOperationException("The current connection cannot be verified.");
        }

        var check = config.SpeedTestItem.SpeedPingTestUrl;
        var hash = active ? V2pnUpdatePlan.HashFile(path) : "";
        return new(active, inbound?.LocalPort ?? 0, inbound?.AllowLANConn == true,
            config.SystemProxyItem.SysProxyType == ESysProxyType.ForcedChange,
            string.IsNullOrWhiteSpace(check) ? Global.SpeedPingTestUrls[0] : check,
            hash.Length == 0 ? "" : "xray", hash, V2pnUpdatePlan.HashId(config.IndexId),
            live ?? 0, V2pnConnectionService.Instance.Requests);
    }

    internal static async Task<bool> PrepareAsync(Process process, V2pnUpdatePlan plan,
        Func<V2pnUpdatePlan> capture, Func<bool> blocked, CancellationToken token)
    {
        using var input = process.StandardInput;
        input.AutoFlush = true;
        await input.WriteLineAsync(plan.Encode().AsMemory(), token);
        if (await process.StandardOutput.ReadLineAsync(token) != V2pnUpdatePlan.Ready
            || blocked() || capture() != plan)
        {
            return false;
        }
        await input.WriteLineAsync(V2pnUpdatePlan.Proceed.AsMemory(), token);
        return await process.StandardOutput.ReadLineAsync(token) == V2pnUpdatePlan.Armed
            && !process.HasExited && !blocked() && capture() == plan;
    }

    // Only the specific child started for the trial has the event name. Ordinary starts have no watcher.
    internal static void ListenForRollback()
    {
        if (!OperatingSystem.IsWindows()) return;
        var id = Environment.GetEnvironmentVariable(V2pnUpdatePlan.TrialVariable);
        Environment.SetEnvironmentVariable(V2pnUpdatePlan.TrialVariable, null);
        if (!Guid.TryParseExact(id, "N", out _)) return;
        _ = Task.Run(async () =>
        {
            if (!OperatingSystem.IsWindows()) return;
            try
            {
                using var stop = EventWaitHandle.OpenExisting(@"Local\V2pnRollback-" + id);
                if (stop.WaitOne(TimeSpan.FromMinutes(1)))
                    await AppManager.Instance.AppExitAsync(true);
            }
            catch (WaitHandleCannotBeOpenedException) { }
            catch (UnauthorizedAccessException) { }
        });
    }
}

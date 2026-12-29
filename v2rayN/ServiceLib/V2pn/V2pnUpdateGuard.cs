namespace ServiceLib;

/// <summary>The app keeps serving traffic until the updater has tested the staged package and the active profile.</summary>
public static class V2pnUpdateGuard
{
    /// <summary>
    /// This start is the trial of a new version: AmazTool compares the server and the mode with those before the update for
    /// up to 35 s. What V2pn does by itself at a start (a provider's autoconnect) waits until then, or a good version is
    /// taken for one that changed the connection and rolled back.
    /// </summary>
    public static bool InTrial { get; private set; }

    public static readonly TimeSpan TrialTime = TimeSpan.FromSeconds(40);

    internal static V2pnUpdatePlan Capture()
    {
        var config = ConfigTextHandler.Config;
        var active = !V2pnConnection.IsOff(config);
        var inbound = config.Inbound.FirstOrDefault();
        var live = CoreManager.Instance.ActiveMainPid;
        var path = Path.Combine(Utils.StartupPath(), "binConfigs", Global.CoreConfigFileName);
        if (!Path.TrimEndingDirectorySeparator(Utils.StartupPath()).Equals(
                Path.TrimEndingDirectorySeparator(Utils.GetBaseDirectory()), StringComparison.OrdinalIgnoreCase)
            || active != live.HasValue
            || active && (V2pnCoreWatch.State != EV2pnCoreState.Running || !File.Exists(path) || inbound == null ||
                string.IsNullOrEmpty(config.IndexId) ||
                // The relay of the trusted network listens on the same port as the core, so whose port it is cannot be told.
                inbound.AllowLANConn && config.UiItem.V2pnTrustedLan != null))
        {
            throw new InvalidOperationException("The current connection cannot be verified.");
        }

        var check = config.SpeedTestItem.SpeedPingTestUrl;
        var hash = active ? V2pnUpdatePlan.HashFile(path) : "";
        // The tunnel and a second core cannot be tried beside the ones in use, and other cores' check commands may go to the
        // network. Those connections are protected by the check before, the trial after and the way back.
        var testable = AppManager.Instance.RunningCoreType == ECoreType.Xray && !config.TunModeItem.EnableTun
            && CoreManager.Instance.ActiveHelperPid == null;
        return new(active, inbound?.LocalPort ?? 0, inbound?.AllowLANConn == true,
            inbound is { AllowLANConn: true, NewPort4LAN: false }, (int)config.SystemProxyItem.SysProxyType, config.TunModeItem.EnableTun,
            string.IsNullOrWhiteSpace(check) ? Global.SpeedPingTestUrls[0] : check,
            hash.Length == 0 ? "" : testable ? V2pnUpdatePlan.CheckedCore : V2pnUpdatePlan.OtherCore, hash, V2pnUpdatePlan.HashId(config.IndexId),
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
        InTrial = true;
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

namespace v2rayN.Desktop.Common;

/// <summary>
/// When V2pn looks for a new version of itself: shortly after start, then every few hours. With
/// automatic updates on, a found version downloads in the background and installs at the next
/// start, so an open connection is never cut by an update the person did not ask for.
/// </summary>
internal static class AppUpdates
{
    // Long enough for the window, the core and the connection to settle first.
    private static readonly TimeSpan FirstCheck = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan Every = TimeSpan.FromHours(6);
    // A check that got no answer is repeated sooner, a little later each time.
    private static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(15);

    private static DispatcherTimer? _timer;

    public static bool Auto(Config config) => config.UiItem.V2pnAutoUpdate ?? true;

    /// <summary>
    /// Installs a package that finished downloading in an earlier session. Returns true when V2pn
    /// is closing for it.
    /// </summary>
    public static async Task<bool> InstallPendingAtStartAsync(Config config, Action<string> announce)
    {
        var updater = V2pnAppUpdater.Instance;
        // In the always-connected mode nobody may be there to see an update fail: it waits for the person's click.
        if (V2pnAlwaysOn.On(config) || !Auto(config) || !updater.Supported || updater.FindPending() is not { } pending)
        {
            return false;
        }
        // The updater compares the connection before and after, so there has to be one before: this early the core may not
        // even be started. No connection within the minute is no reason to update either; the next start tries again.
        if (!V2pnConnection.IsOff(config) && !await ConnectionVerifiedAsync(config))
        {
            return false;
        }
        announce(string.Format(L.UpdInstalling, pending.Version));
        // Lets the message paint before AmazTool closes the window.
        await Task.Delay(1200);
        if (await updater.InstallAsync())
        {
            return true;
        }
        if (updater.Error is { Length: > 0 } reason)
        {
            announce(reason);
        }
        return false;
    }

    private static readonly TimeSpan VerifyLimit = TimeSpan.FromSeconds(60);

    private static async Task<bool> ConnectionVerifiedAsync(Config config)
    {
        for (var waited = System.Diagnostics.Stopwatch.StartNew(); waited.Elapsed < VerifyLimit; await Task.Delay(500))
        {
            if (V2pnConnection.IsOff(config))
            {
                return false;
            }
            if (V2pnCoreWatch.State == EV2pnCoreState.Running && StatusBarViewModel.Instance.CurrentAvailability.IsAvailable)
            {
                return true;
            }
        }
        return false;
    }

    public static void Start(Config config)
    {
        if (_timer != null || !V2pnAppUpdater.Instance.Supported)
        {
            return;
        }
        var retry = FirstRetry;
        _timer = new DispatcherTimer(FirstCheck, DispatcherPriority.Background, async (_, _) =>
        {
            _timer!.Interval = Every;
            await CheckAsync(config);
            var updater = V2pnAppUpdater.Instance;
            if (updater.State == EV2pnUpdateState.Failed && !updater.InstallFailed)
            {
                _timer.Interval = retry;
                retry = TimeSpan.FromTicks(Math.Min(retry.Ticks * 2, Every.Ticks));
            }
            else
            {
                retry = FirstRetry;
            }
        });
        _timer.Start();
    }

    public static Task CheckAsync(Config config) => V2pnAppUpdater.Instance.CheckAsync(download: Auto(config));
}

namespace ServiceLib.ViewModels;

// V2pn: "Всегда на связи" on the running connection: what V2pnAlwaysOnSupervisor sees of it and does with it.
public partial class MainWindowViewModel
{
    private V2pnAlwaysOnSupervisor? _alwaysOn;
    private readonly CancellationTokenSource _alwaysOnEnd = new();

    // The supervisor itself restarts the connection now; what comes of it goes back to it by its own way.
    private volatile bool _alwaysOnActs;

    /// <summary>A server's country by its name or its partner's word; the window sets it.</summary>
    public Func<ProfileItem, string?>? CountryOf { get; set; }

    /// <summary>A command or the person is choosing a server right now; the window sets it.</summary>
    public Func<bool>? ChoosingServer { get; set; }

    /// <summary>Called once by the window, after it has set the two above; goes on when the start itself is done.</summary>
    public async Task StartAlwaysOnAsync()
    {
        try
        {
            await Initialized;
        }
        catch (Exception ex)
        {
            // Whatever went wrong at the start: the connection is still to be kept.
            Logging.SaveLog(nameof(StartAlwaysOnAsync), ex);
        }
        var supervisor = _alwaysOn = new V2pnAlwaysOnSupervisor(new AlwaysOnHost(this));
        _ = Task.Run(async () =>
        {
            if (V2pnUpdateGuard.InTrial)
            {
                // The updater compares the server with the one before the update; it must not change under it. And it may
                // yet put the old version back: a run of the task in that moment would hold the program's file.
                await Task.Delay(V2pnUpdateGuard.TrialTime);
            }
            // On its own: Task Scheduler can be slow or stuck, and the connection does not wait for it.
            _ = Task.Run(() => V2pnRevive.SyncAsync(_config));
            await supervisor.RunAsync(_alwaysOnEnd.Token);
        });
        V2pnRevive.WatchWindow(() => V2pnAlwaysOn.Keeping(_config), action => RxSchedulers.MainThreadScheduler.Schedule(action));
    }

    /// <summary>
    /// Turns the mode on or off. It needs V2pn to start with the system: after a restart of the computer there is nobody to
    /// start it. That switch is turned on with the mode and stays when the mode ends.
    /// </summary>
    public async Task SetAlwaysOnAsync(bool on)
    {
        var stoodIn = V2pnAlwaysOn.Item(_config).Routes is { Count: > 0 };
        V2pnAlwaysOn.Set(_config, on, DateTimeOffset.UtcNow);
        var startsWithSystem = on && !_config.GuiItem.AutoRun;
        if (startsWithSystem)
        {
            _config.GuiItem.AutoRun = true;
        }
        await ConfigTextHandler.SaveConfig();
        Logging.SaveLog($"V2pn always on: turned {(on ? "on" : "off")}");
        // The core learns with its next start what the mode needs of it: the names of all servers in VPN mode, and how to be
        // asked for each program and site with a server of its own. The person is here now, so the second it takes is best
        // spent now. Without either there is nothing to learn, and the connection is not touched. When the mode is turned off,
        // pinned programs go back to their own servers. Under work protection the supervisor does it once that ends.
        if (!V2pnConnection.IsOff(_config) && !V2pnWorkGuard.Active && (on
            ? _config.TunModeItem.EnableTun || (await V2pnOwnRoutes.AllAsync(_config, (await ConfigDbHandler.GetDefaultRouting())?.RuleSet, _ => null)).Count > 0
            : stoodIn))
        {
            await Reload();
        }
        _alwaysOn?.Nudge();
        await Task.Run(async () =>
        {
            if (startsWithSystem)
            {
                await AutoStartupHandler.UpdateTask(_config);
            }
            await V2pnRevive.SyncAsync(_config);
        });
    }

    /// <summary>The mode's options were changed in the settings: they count from now on.</summary>
    public async Task SaveAlwaysOnOptionsAsync()
    {
        await ConfigTextHandler.SaveConfig();
        _alwaysOn?.Nudge();
    }

    private static Task<T> OnMainAsync<T>(Func<Task<T>> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        RxSchedulers.MainThreadScheduler.Schedule(async () =>
        {
            try
            {
                done.SetResult(await work());
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        return done.Task;
    }

    private sealed class AlwaysOnHost(MainWindowViewModel vm) : IV2pnAlwaysOnHost
    {
        private static Config Config => _config;
        private StatusBarViewModel Status => vm.StatusBarViewModel;

        public V2pnAlwaysOnItem Item => V2pnAlwaysOn.Item(Config);

        // A V2pn that is closing keeps nothing: its proxy and cores are being taken down on purpose.
        public bool Wanted => !V2pnConnection.IsOff(Config) && !V2pnRunTrail.Ending;

        public bool Busy => vm._bypassTune != null || vm.ChoosingServer?.Invoke() == true;

        public bool Protected => V2pnWorkGuard.Active;

        public string? ServerId => Config.IndexId;

        public long Revision => (long)vm._reloadGate.Requests + V2pnConnectionService.Instance.Requests;

        public bool CoreUp => V2pnCoreWatch.State == EV2pnCoreState.Running && CoreManager.Instance.IsConnectionAlive;

        public bool CoreStarting => vm._reloadGate.Busy || V2pnCoreWatch.State is EV2pnCoreState.Starting or EV2pnCoreState.Restarting;

        public bool LocalFault => V2pnCoreWatch.State == EV2pnCoreState.Failed && (V2pnCoreWatch.FailureCause == EV2pnFailureCause.PortBusy
            || V2pnCoreWatch.CoreError is { Kind: EV2pnCoreErrorKind.RuleList or EV2pnCoreErrorKind.PortInUse or EV2pnCoreErrorKind.NoPermission });

        public async Task<bool> FaultIsServersAsync() =>
            V2pnCoreWatch.CoreError is { Kind: EV2pnCoreErrorKind.RuleList } && ServerId is { Length: > 0 } id
            && await ConfigDbQuery.GetProfileItem(id) is { } server
            && (server.ConfigType == EConfigType.Custom || V2pnProviderRouting.For(server) != null);

        public bool Tunnel => Config.TunModeItem.EnableTun;

        public DateTimeOffset Now => DateTimeOffset.UtcNow;

        public Task DelayAsync(TimeSpan time, CancellationToken ct) => Task.Delay(time, ct);

        #region Looking

        private static readonly TimeSpan BeatTimeout = TimeSpan.FromSeconds(6);
        private int _beatUrl;

        // The site that answered last is asked next: one that is down or closed at the server's exit is left after one miss
        // instead of starting a full check every time its turn comes.
        public Task<bool> BeatAsync(CancellationToken ct) => AskAsync(V2pnAlwaysOn.CheckUrls[_beatUrl % V2pnAlwaysOn.CheckUrls.Length], ct);

        private async Task<bool> AskAsync(string url, CancellationToken ct)
        {
            var proxy = Status.CurrentProbeProxy()
                // A whole config of the person's own has no check port; its local port is asked, by its own rules.
                ?? new WebProxy($"socks5://{Global.Loopback}:{AppManager.Instance.GetLocalPort(EInboundProtocol.socks)}");
            return await AskAsync(proxy, url, ct);
        }

        private async Task<bool> AskAsync(IWebProxy proxy, string url, CancellationToken ct)
        {
            using var client = new HttpClient(new SocketsHttpHandler { Proxy = proxy, UseProxy = true, AllowAutoRedirect = false });
            var result = await ConnectionHandler.ProbeHttpAsync(client, url, BeatTimeout, ct);
            if (!result.IsAvailable)
            {
                _beatUrl++;
            }
            return result.IsAvailable;
        }

        public async Task<bool> CheckAsync(CancellationToken ct) =>
            await CarriesAsync(await OnMainAsync(Status.RecheckAvailabilityAsync) ?? Status.CurrentAvailability, ct);

        /// <summary>
        /// Whether a check means the server carries traffic. A redirect or a strange status can be the fault of the check site,
        /// and can be the page of a provider whose plan has ended; so can a good answer that came over plain HTTP. Sites that
        /// nobody on the way can answer for tell which.
        /// </summary>
        private async Task<bool> CarriesAsync(AvailabilityCheckResult check, CancellationToken ct)
        {
            if (V2pnAlwaysOn.Proves(check, Config.SpeedTestItem.SpeedPingTestUrl) is { } known)
            {
                return known;
            }
            foreach (var url in V2pnAlwaysOn.CheckUrls)
            {
                if (await AskAsync(url, ct))
                {
                    return true;
                }
            }
            return false;
        }

        // Addresses that answer anywhere, in Russia too when only approved ones pass; two need no name lookup.
        private static readonly (string Host, int Port)[] InternetHosts =
            [("77.88.8.8", 53), ("1.1.1.1", 443), ("ya.ru", 443), ("vk.com", 443), ("www.msftconnecttest.com", 80)];

        public async Task<bool?> InternetAsync(CancellationToken ct)
        {
            if (!NetworkInterface.GetIsNetworkAvailable())
            {
                return false;
            }
            if (Config.TunModeItem.EnableTun)
            {
                // Past the tunnel nothing can be asked; without any route the answer is known all the same.
                return V2pnNetworkReady.Now() ? null : false;
            }
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(5));
            var asks = InternetHosts.Select(h => ReachesAsync(h.Host, h.Port, limit.Token)).ToList();
            while (asks.Count > 0)
            {
                var one = await Task.WhenAny(asks);
                if (await one)
                {
                    await limit.CancelAsync();
                    return true;
                }
                asks.Remove(one);
            }
            ct.ThrowIfCancellationRequested();
            return false;
        }

        private static async Task<bool> ReachesAsync(string host, int port, CancellationToken ct)
        {
            try
            {
                using var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                await socket.ConnectAsync(host, port, ct);
                return true;
            }
            catch (Exception ex) when (ex is SocketException or OperationCanceledException)
            {
                return false;
            }
        }

        #endregion Looking

        #region Servers

        public async Task<ProfileItem?> FindAsync(string id) => await ConfigDbQuery.GetProfileItem(id);

        public string? CountryOf(ProfileItem server) => vm.CountryOf?.Invoke(server);

        public bool Flaky(string id) => V2pnDelayHistory.Flaky(V2pnDelayHistory.Instance.Get(id))
            || (ServerUsageManager.Enabled && ServerUsageManager.Instance.Get(id) is { Tests: >= 4 } usage && usage.AnswerRate < 0.5);

        public async Task<List<List<V2pnStandIn>>> WavesAsync(V2pnHome home, string? currentId, Func<string, bool> resting)
        {
            var servers = await ConfigDbQuery.ProfileItems(string.Empty) ?? [];
            var delays = (await ProfileExManager.Instance.GetProfileExs()).GroupBy(e => e.IndexId).ToDictionary(g => g.Key, g => g.First().Delay);
            return V2pnAlwaysOnPlan.Waves(home, currentId, servers, CountryOf,
                p => V2pnPartnerLive.Instance.Hidden(p.Subid, p.Remarks, p.Address), id => delays.GetValueOrDefault(id), resting);
        }

        // Test cores choose their ports by what is in use: the next one starts when the one before it has taken its own.
        private static readonly TimeSpan CoresApart = TimeSpan.FromSeconds(1.5);

        /// <summary>
        /// Each kind of core beside the others, the nearest server's first. One after another, as a test by hand runs, the
        /// second kind would be asked only after the silent servers of the first had used up their time, and an answer from
        /// another country would win over a server of the person's own that nobody had asked yet.
        /// </summary>
        public async Task ProbeAsync(IReadOnlyList<ProfileItem> servers, Action<string, int> answered, CancellationToken ct)
        {
            var kinds = servers.GroupBy(s => s.ConfigType == EConfigType.Custom ? (ECoreType?)null : AppManager.Instance.GetCoreType(s, s.ConfigType));
            await Task.WhenAll(kinds.Select((kind, index) => Task.Run(async () =>
            {
                await Task.Delay(CoresApart * index, ct);
                var service = new SpeedtestService(Config, result =>
                {
                    if (result.IndexId.IsNotEmpty() && int.TryParse(result.Delay, out var delay) && delay > 0)
                    {
                        answered(result.IndexId, delay);
                    }
                    return Task.CompletedTask;
                });
                await service.RunLoop(ESpeedActionType.Realping, kind.ToList(), ct);
            }, CancellationToken.None)));
        }

        #endregion Servers

        #region Programs and sites with a server of their own

        public async Task<List<V2pnOwnRoute>> RoutesAsync()
        {
            if (!Status.RouteProbeProxy(string.Empty).Known)
            {
                return [];
            }
            return await AllRoutesAsync();
        }

        private async Task<List<V2pnOwnRoute>> AllRoutesAsync()
        {
            // With the provider's rules in the place of the person's own, only the pins are in effect.
            var provider = AppManager.Instance.RunningCoreType == ECoreType.Xray && ServerId is { Length: > 0 } id
                && V2pnProviderRouting.For(await ConfigDbQuery.GetProfileItem(id)) != null;
            var routing = provider ? null : await ConfigDbHandler.GetDefaultRouting();
            return await V2pnOwnRoutes.AllAsync(Config, routing?.RuleSet, server => CountryOf(server));
        }

        public async Task<bool> RoutesUnknownAsync() => Status.RunsWithoutRoutes && (await AllRoutesAsync()).Count > 0;

        public bool CanCarry(ProfileItem server) => V2pnOwnRoutes.CanCarry(server,
            AppManager.Instance.RunningCoreType == ECoreType.sing_box ? ECoreType.sing_box : ECoreType.Xray, CoreManager.Instance.ActiveHelperPid != null);

        public async Task<bool> RouteBeatAsync(V2pnOwnRoute route, CancellationToken ct) =>
            Status.RouteProbeProxy(V2pnOwnRoutes.Tag(route)).Proxy is { } proxy
            && await AskAsync(proxy, V2pnAlwaysOn.CheckUrls[_beatUrl % V2pnAlwaysOn.CheckUrls.Length], ct);

        public async Task StandInAsync(V2pnOwnRoute route, string? serverId)
        {
            V2pnOwnRoutes.Keep(Item, route, serverId);
            await SaveAsync();
        }

        public void RouteMoved(V2pnRouteMove move)
        {
            V2pnHistory.Note("auto-switch");
            V2pnOwnRoutes.Moved.Publish(move);
        }

        #endregion Programs and sites with a server of their own

        #region Acting

        private static readonly TimeSpan ConnectLimit = TimeSpan.FromSeconds(45);

        public async Task<bool> SwitchAsync(string id, CancellationToken ct)
        {
            var chosen = await OnMainAsync(async () =>
            {
                if (await ConfigDbQuery.GetProfileItem(id) == null || await ConfigTextHandler.SetDefaultServerIndex(id) != 0)
                {
                    return false;
                }
                Status.InvalidateAvailability();
                await vm.ProfilesViewModel.RefreshServers();
                return true;
            });
            return chosen && await ConnectAsync(id, ct);
        }

        public Task<bool> RestartAsync(CancellationToken ct) => ConnectAsync(ServerId, ct);

        /// <summary>
        /// Connects through the selected server and waits for the check of the new connection, the same one the window shows.
        /// </summary>
        private async Task<bool> ConnectAsync(string? id, CancellationToken ct)
        {
            vm._alwaysOnActs = true;
            try
            {
                await OnMainAsync(async () =>
                {
                    await vm.Reload();
                    return true;
                });
                await vm._reloadGate.WhenIdleAsync();
                for (var waited = Stopwatch.StartNew(); waited.Elapsed < ConnectLimit; await Task.Delay(150, ct))
                {
                    if (Config.IndexId != id || !Wanted)
                    {
                        return false;
                    }
                    if (!vm._reloadGate.Busy && V2pnCoreWatch.State is EV2pnCoreState.Failed or EV2pnCoreState.Stopped)
                    {
                        return false;
                    }
                    var check = Status.CurrentAvailability;
                    if (check.IsAvailable || check.IsFailure || check.State == AvailabilityState.Unsupported)
                    {
                        return await CarriesAsync(check, ct);
                    }
                }
                return false;
            }
            finally
            {
                vm._alwaysOnActs = false;
            }
        }

        /// <summary>
        /// The lists went missing (another program replaced them, or the source changed): every configuration is refused
        /// then, whatever the server. On 2026-12-29 that kept V2pn off for five minutes with working servers in the list.
        /// </summary>
        public async Task<bool> RepairAsync(CancellationToken ct)
        {
            if (V2pnCoreWatch.CoreError is not { Kind: EV2pnCoreErrorKind.RuleList })
            {
                return false;
            }
            var route = Status.SelectedRouting;
            var russian = route?.Id is "v2pn-ru-direct" or "v2pn-blocked-only"
                || route?.RuleSet?.Contains("geosite:ru-", StringComparison.OrdinalIgnoreCase) == true;
            var download = vm.DownloadRuleListsAsync(russian);
            await Task.WhenAny(download, Task.Delay(TimeSpan.FromMinutes(5), ct));
            ct.ThrowIfCancellationRequested();
            return download.IsCompletedSuccessfully && download.Result;
        }

        private static readonly TimeSpan SubsLimit = TimeSpan.FromSeconds(90);

        public async Task<bool> RefreshSubscriptionsAsync(CancellationToken ct)
        {
            static async Task<HashSet<string>> Known() => (await ConfigDbQuery.ProfileItems(string.Empty) ?? [])
                .Select(p => string.Join('\n', p.IndexId, p.ConfigType, p.Address, p.Port, p.Password, p.Network, p.Sni, p.PublicKey, p.ShortId))
                .ToHashSet();
            var before = await Known();
            // Directly: through a dead server nothing comes.
            var update = vm.UpdateSubscriptionProcess(string.Empty, false);
            await Task.WhenAny(update, Task.Delay(SubsLimit, ct));
            ct.ThrowIfCancellationRequested();
            return !before.SetEquals(await Known());
        }

        public async Task<bool> TryBypassAsync(CancellationToken ct) =>
            V2pnBypass.AutoTune(Config) && await vm.TuneBypassAsync(manual: false) is { Worked: true };

        #endregion Acting

        #region The system proxy

        private readonly Queue<DateTimeOffset> _proxyTaken = new();
        private DateTimeOffset _proxyLeft = DateTimeOffset.MinValue;

        /// <summary>
        /// Another program may switch the system proxy off or to itself (a second VPN client, a debugging proxy, an updater);
        /// the connection then works and carries nothing. It is put back, but a program that insists is not fought forever.
        /// </summary>
        public async Task HoldProxyAsync()
        {
            if (!OperatingSystem.IsWindows() || !Wanted || Now < _proxyLeft || !SysProxyHandler.WindowsProxyTaken(Config))
            {
                return;
            }
            while (_proxyTaken.TryPeek(out var at) && Now - at > TimeSpan.FromMinutes(10))
            {
                _proxyTaken.Dequeue();
            }
            if (_proxyTaken.Count >= 5)
            {
                _proxyTaken.Clear();
                _proxyLeft = Now + TimeSpan.FromHours(1);
                Log("V2pn always on: another program keeps changing the system proxy; it is left alone for an hour");
                return;
            }
            _proxyTaken.Enqueue(Now);
            Log("V2pn always on: the system proxy was changed by another program; set again");
            await SysProxyHandler.UpdateSysProxy(Config, false);
        }

        public async Task ReleaseProxyAsync()
        {
            if (V2pnKillSwitch.On(Config) || Config.TunModeItem.EnableTun)
            {
                return;
            }
            Log("V2pn always on: no core has run for a while; programs go directly until one does");
            await SysProxyHandler.UpdateSysProxy(Config, true);
        }

        #endregion The system proxy

        public async Task SaveAsync() => await ConfigTextHandler.SaveConfig();

        public void Say(V2pnAlwaysOnStatus status)
        {
            V2pnKeepAwake.Set(status.Phase != EV2pnAlwaysOnPhase.Off && Item.KeepAwake);
            V2pnAlwaysOn.Say(status);
        }

        public void Moved(V2pnAlwaysOnMove move)
        {
            V2pnHistory.Note("auto-switch");
            V2pnAlwaysOn.Moved.Publish(move);
        }

        public void Log(string message) => Logging.SaveLog(message);
    }
}

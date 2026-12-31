namespace ServiceLib.ViewModels;

public partial class MainWindowViewModel : MyReactiveObject
{
    public Interaction<RxVoid, string?> ReadTextFromClipboardInteraction { get; } = new();
    public Interaction<RxVoid, byte[]?> ScanScreenInteraction { get; } = new();
    public Interaction<RxVoid, string?> BrowseImageFileInteraction { get; } = new();
    public Interaction<bool?, RxVoid> ShowHideWindowInteraction { get; } = new();

    public bool DesignMode { get; set; }

    public ProfilesViewModel ProfilesViewModel { get; } = new();
    public MsgViewModel MsgViewModel { get; } = new();
    public ClashProxiesViewModel ClashProxiesViewModel { get; } = new();
    public ClashConnectionsViewModel ClashConnectionsViewModel { get; } = new();
    public CheckUpdateViewModel CheckUpdateViewModel { get; } = new();
    public BackupAndRestoreViewModel BackupAndRestoreViewModel { get; } = new();
    public StatusBarViewModel StatusBarViewModel { get; } = StatusBarViewModel.Instance;

    #region Menu

    //servers
    public ReactiveCommand<RxVoid, RxVoid> AddVmessServerCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> AddVlessServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddShadowsocksServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddSocksServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddHttpServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddTrojanServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddHysteria2ServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddTuicServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddWireguardServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddAnytlsServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddNaiveServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddMasqueServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddCustomServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddCustomOutboundServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddPolicyGroupServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddProxyChainServerCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaClipboardCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaScanCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> AddServerViaImageCmd { get; }

    //Subscription
    public ReactiveCommand<RxVoid, RxVoid> SubSettingCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> SubUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubUpdateViaProxyCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubGroupUpdateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubGroupUpdateViaProxyCmd { get; }

    //Setting
    public ReactiveCommand<RxVoid, RxVoid> OptionSettingCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RoutingSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> DNSSettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> FullConfigTemplateCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> GlobalHotkeySettingCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> RebootAsAdminCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ClearServerStatisticsCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> OpenTheFileLocationCmd { get; }

    //Presets
    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetDefaultCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetRussiaCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> RegionalPresetIranCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> ReloadCmd { get; }

    [Reactive]
    public partial bool BlReloadEnabled { get; set; }

    [Reactive]
    public partial bool ShowClashUI { get; set; }

    [Reactive]
    public partial int TabMainSelectedIndex { get; set; }

    [Reactive] public partial bool BlIsWindows { get; set; }

    [Reactive] public partial bool BlNewUpdate { get; set; }

    [Reactive] public partial EGirdOrientation MainGirdOrientation { get; set; }

    #endregion Menu

    #region Init

    public MainWindowViewModel()
    {
        _config = ConfigTextHandler.Config;
        BlIsWindows = Utils.IsWindows();
        MainGirdOrientation = _config.UiItem.MainGirdOrientation;

        #region WhenAnyValue && ReactiveCommand

        //servers
        AddVmessServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.VMess);
        });
        AddVlessServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.VLESS);
        });
        AddShadowsocksServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Shadowsocks);
        });
        AddSocksServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.SOCKS);
        });
        AddHttpServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.HTTP);
        });
        AddTrojanServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Trojan);
        });
        AddHysteria2ServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Hysteria2);
        });
        AddTuicServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.TUIC);
        });
        AddWireguardServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.WireGuard);
        });
        AddAnytlsServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Anytls);
        });
        AddNaiveServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Naive);
        });
        AddMasqueServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.MASQUE);
        });
        AddCustomServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Custom);
        });
        AddCustomOutboundServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.Outbound);
        });
        AddPolicyGroupServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.PolicyGroup);
        });
        AddProxyChainServerCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerAsync(EConfigType.ProxyChain);
        });
        AddServerViaClipboardCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaClipboardAsync(null);
        });
        AddServerViaScanCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaScanAsync();
        });
        AddServerViaImageCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await AddServerViaImageAsync();
        });

        //Subscription
        SubSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await SubSettingAsync();
        });

        SubUpdateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess("", false);
        });
        SubUpdateViaProxyCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess("", true);
        });
        SubGroupUpdateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(_config.SubIndexId, false);
        });
        SubGroupUpdateViaProxyCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await UpdateSubscriptionProcess(_config.SubIndexId, true);
        });

        //Setting
        OptionSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await OptionSettingAsync();
        });
        RoutingSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await RoutingSettingAsync();
        });
        DNSSettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await DNSSettingAsync();
        });
        FullConfigTemplateCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await FullConfigTemplateAsync();
        });
        GlobalHotkeySettingCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            var globalHotkeySettingViewModel = new GlobalHotkeySettingViewModel();
            if (await AppManager.Instance.WindowDialog.ShowDialogAsync(globalHotkeySettingViewModel) == true)
            {
                NoticeManager.Instance.Enqueue(ResUI.OperationSuccess);
            }
        });
        RebootAsAdminCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            if (V2pnWorkGuard.WarnIfActive()) return;
            await AppManager.Instance.RebootAsAdmin();
        });
        ClearServerStatisticsCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ClearServerStatistics();
        });
        OpenTheFileLocationCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await OpenTheFileLocation();
        });

        ReloadCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            // F5 and the menu are planned restarts. Reload() itself also serves emergency recovery.
            if (CoreManager.Instance.IsConnectionAlive && V2pnWorkGuard.WarnIfActive()) return;
            await Reload();
        });

        RegionalPresetDefaultCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Default);
        });

        RegionalPresetRussiaCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Russia);
        });

        RegionalPresetIranCmd = ReactiveCommand.CreateFromTask(async () =>
        {
            await ApplyRegionalPreset(EPresetType.Iran);
        });

        #endregion WhenAnyValue && ReactiveCommand

        #region AppEvents

        AppEvents.AddServerViaClipboardRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaClipboardAsync(null));

        AppEvents.HasUpdateNotified
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(bl => BlNewUpdate = bl);

        // V2pn: the core died on its own. Not SubscribeAsync: the handler waits out the restart pause,
        // and a later exit must not queue behind it.
        V2pnCoreWatch.CoreExited
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(code => _ = OnCoreExitedAsync(code));

        #endregion AppEvents

        ProfilesViewModel.RefreshServersRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await RefreshServersDispatcherAsync());

        var vmReloadRequestedList = new List<IObservable<RxVoid>>
        {
            ProfilesViewModel.ReloadRequested.AsObservable(),
            StatusBarViewModel.ReloadRequested.AsObservable(),
            CheckUpdateViewModel.ReloadRequested.AsObservable(),
        };

        foreach (var reloadRequested in vmReloadRequestedList)
        {
            reloadRequested
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .SubscribeAsync(async _ => await Reload());
        }

        StatusBarViewModel.AddServerViaScanRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaScanAsync());

        StatusBarViewModel.AddServerViaClipboardRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async _ => await AddServerViaClipboardAsync(null));

        StatusBarViewModel.ShowHideWindowRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async blShow =>
            {
                await ShowHideWindowInteraction.HandleSafe(blShow);
            });

        StatusBarViewModel.SubscriptionsUpdateRequested
            .AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .SubscribeAsync(async blProxy => await UpdateSubscriptionProcess("", blProxy));

        // The app is closing: a network event now must not restart the core that is being stopped, or start a check.
        AppEvents.AppExitRequested
            .AsObservable()
            .Subscribe(_ =>
            {
                _networkWatch?.Dispose();
                _alwaysOnEnd.Cancel();
            });

        Initialized = Init();
    }

    /// <summary>V2pn: the start is done (lists loaded, the core started or left off as it was); the provider's start defaults wait for it.</summary>
    public Task Initialized { get; } = Task.CompletedTask;

    private async Task Init()
    {
        AppManager.Instance.ShowInTaskbar = true;

        if (DesignMode)
        {
            return;
        }

        //await ConfigDbHandler.InitBuiltinRouting();
        await ConfigDbHandler.InitBuiltinDNS();
        await ConfigDbHandler.InitBuiltinFullConfigTemplate();
        V2pnHistory.Start();
        await ProfileExManager.Instance.Init();
        await CoreManager.Instance.Init(_config, UpdateHandler);
        await CertPemManager.Instance.Init(_config);
        TaskManager.Instance.RegUpdateTask(_config, UpdateTaskHandler);

        if (_config.GuiItem.EnableStatistics || _config.GuiItem.DisplayRealTimeSpeed)
        {
            await StatisticsManager.Instance.Init(_config, UpdateStatisticsHandler);
        }
        await RefreshServersDispatcherAsync();

        if (V2pnBypass.On(_config) || V2pnHistory.Enabled)
        {
            await V2pnNetworkId.RefreshAsync();
        }
        await Reload();
        _networkWatch = new V2pnNetworkWatch(async reason =>
        {
            await OnNetworkSettledAsync(reason);
            _alwaysOn?.Nudge();
        });
        _networkWatch.Start();
        // The adapters as they are now, so the first network event can say what changed.
        _ = Task.Run(V2pnNetworkSnapshot.Change);
    }

    private V2pnNetworkWatch? _networkWatch;
    private volatile string? _runningBindInterface;

    private static readonly TimeSpan NetworkReadyLimit = TimeSpan.FromSeconds(45);

    /// <summary>
    /// V2pn: the network changed or the computer woke. The server, mode and route stay as they are; the running
    /// connection is checked again. A connection the person switched off stays off. When nothing answers, the
    /// core is restarted once: its open connections may still be bound to the network that is gone.
    /// </summary>
    private async Task OnNetworkSettledAsync(string reason)
    {
        var requests = _reloadGate.Requests;
        bool StillCurrent() => requests == _reloadGate.Requests && !V2pnConnection.IsOff(_config)
            && CoreManager.Instance.IsConnectionAlive;
        if (!StillCurrent() || !NetworkInterface.GetIsNetworkAvailable())
        {
            return;
        }
        Logging.SaveLog($"V2pn: {reason}; checking the connection again ({V2pnNetworkSnapshot.Change()})");
        V2pnDiagnostics.NoteNetworkEvent(reason);
        V2pnHistory.Note("network");
        // After a wake the adapters come up one by one; a check made before there is a route proves nothing, and a core
        // restarted then meets a network that is not there. Wait for a route (up to 45 s) before judging the connection.
        var bindInterface = _runningBindInterface;
        var waited = await V2pnNetworkReady.WaitAsync(NetworkReadyLimit,
            () => !StillCurrent() || V2pnNetworkReady.NowFor(bindInterface));
        if (!StillCurrent())
        {
            return;
        }
        if (waited == null)
        {
            Logging.SaveLog($"V2pn: no usable route after {NetworkReadyLimit.TotalSeconds:0} s; checking anyway");
        }
        else if (waited.Value >= TimeSpan.FromSeconds(1))
        {
            Logging.SaveLog($"V2pn: the network had a usable route after {waited.Value.TotalSeconds:0.#} s");
        }
        if (V2pnHistory.Enabled && !V2pnBypass.On(_config)) await V2pnNetworkId.RefreshAsync();
        if (await ApplyBypassForNetworkAsync())
        {
            return;
        }
        var done = new TaskCompletionSource<AvailabilityCheckResult?>();
        RxSchedulers.MainThreadScheduler.Schedule(async () =>
        {
            try
            {
                done.SetResult(StillCurrent() ? await StatusBarViewModel.RecheckAvailabilityAsync() : null);
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        var result = await done.Task;
        if (result?.CanSearchForReplacement == true)
        {
            RxSchedulers.MainThreadScheduler.Schedule(() =>
            {
                if (StillCurrent() && !_reloadGate.Busy)
                {
                    V2pnHistory.Note("restart");
                    Logging.SaveLog("V2pn: no answer after the network change; restarting the core once");
                    _ = Reload();
                }
            });
        }
    }

    #endregion Init

    #region Actions

    private async Task UpdateHandler(bool notify, string msg)
    {
        NoticeManager.Instance.SendMessage(msg);
        if (notify)
        {
            NoticeManager.Instance.Enqueue(msg);
        }
        await Task.CompletedTask;
    }

    private async Task UpdateTaskHandler(bool success, string msg)
    {
        NoticeManager.Instance.SendMessageEx(msg);
        if (success)
        {
            await RefreshServersDispatcherAsync();

            // V2pn: after a subscription update, restart the core only when the server in use changed.
            if (msg == ResUI.MsgUpdateSubscriptionEnd && await RunningConnectionUnchangedAsync())
            {
                // A later refresh can undo a key rotation that never reached the running core.
                // Do not keep offering a disruptive reconnect for settings already in use.
                V2pnWorkGuard.MarkPending(false);
                V2pnHistory.Note("unchanged");
                Logging.SaveLog("V2pn: subscription updated, the server in use is unchanged; core left running");
            }
            // V2pn: the server in use got new settings (a rotated key, another SNI). The core must take them
            // whichever subscription the list shows; v2rayN reloads only for the subscription that is open.
            else if (V2pnWorkGuard.Active && CoreManager.Instance.IsConnectionAlive &&
                (msg == ResUI.MsgUpdateSubscriptionEnd || _config.IndexId != _config.PreIndexId))
            {
                V2pnWorkGuard.MarkPending();
                V2pnHistory.Note("deferred");
                NoticeManager.Instance.SendMessageAndEnqueue(V2pnWorkGuard.Warning);
            }
            else if (msg == ResUI.MsgUpdateSubscriptionEnd && _runningConnectionKey != null && CoreManager.Instance.IsCoreAlive)
            {
                Logging.SaveLog("V2pn: subscription updated, the server in use changed; core reloaded");
                await Reload();
            }
            else if (_config.IndexId != _config.PreIndexId)
            {
                await Reload();
            }

            if (_config.UiItem.EnableAutoAdjustMainLvColWidth)
            {
                await ProfilesViewModel.AdjustMainLvColWidth();
            }
        }
    }

    private async Task UpdateStatisticsHandler(ServerSpeedItem update)
    {
        V2pnHistory.Traffic(update.ProxyDown + update.ProxyUp);
        if (!AppManager.Instance.ShowInTaskbar)
        {
            return;
        }
        AppEvents.DispatcherStatisticsRequested.Publish(update);
        await Task.CompletedTask;
    }

    #endregion Actions

    #region Servers && Groups

    private readonly SemaphoreSlim _refreshServersSemaphore = new(1, 1);

    private async Task RefreshServers()
    {
        await ProfilesViewModel.RefreshServersBiz();
        await StatusBarViewModel.RefreshServersBiz();

        // await Task.Delay(200);
    }

    private async Task RefreshServersDispatcherAsync()
    {
        //await Observable.Start(async () => await RefreshServers(), RxSchedulers.MainThreadScheduler);
        await _refreshServersSemaphore.WaitAsync();
        try
        {
            await Signal.FromAsync(async () =>
            {
                await RefreshServers();
                return RxVoid.Default;
            })
                .SubscribeOn(RxSchedulers.MainThreadScheduler)
                .ToTask();
        }
        finally
        {
            _refreshServersSemaphore.Release();
        }
    }

    private async Task RefreshSubscriptions()
    {
        //await Observable.Start(async () => await ProfilesViewModel.RefreshSubscriptions(), RxSchedulers.MainThreadScheduler);
        await Signal.FromAsync(async () =>
            {
                await ProfilesViewModel.RefreshSubscriptions();
                return RxVoid.Default;
            })
            .SubscribeOn(RxSchedulers.MainThreadScheduler)
            .ToTask();
    }

    #endregion Servers && Groups

    #region Add Servers

    public async Task AddServerAsync(EConfigType eConfigType)
    {
        ProfileItem item = new()
        {
            Subid = _config.SubIndexId,
            ConfigType = eConfigType,
            IsSub = false,
        };

        bool? ret = false;
        if (eConfigType is EConfigType.Custom or EConfigType.Outbound)
        {
            var addServer2ViewModel = new AddServer2ViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServer2ViewModel);
        }
        else if (eConfigType.IsGroupType())
        {
            var addGroupServerViewModel = new AddGroupServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addGroupServerViewModel);
        }
        else
        {
            var addServerViewModel = new AddServerViewModel(item);
            ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(addServerViewModel);
        }
        if (ret == true)
        {
            await RefreshServersDispatcherAsync();
            if (item.IndexId == _config.IndexId)
            {
                await Reload();
            }
        }
    }

    /// <summary>V2pn: the lists catch up with servers and subscriptions added behind their back (a move from another app).</summary>
    public async Task RefreshAfterImportAsync()
    {
        await RefreshSubscriptions();
        await RefreshServersDispatcherAsync();
    }

    /// <returns>How many servers were added; V2pn passes notifyFailure false and words the failure itself.</returns>
    public async Task<int> AddServerViaClipboardAsync(string? clipboardData, bool notifyFailure = true)
    {
        var stringData = clipboardData;
        if (clipboardData == null)
        {
            var result = await ReadTextFromClipboardInteraction.HandleSafe(RxVoid.Default);
            if (result.IsNullOrEmpty())
            {
                if (notifyFailure)
                {
                    NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
                }
                return 0;
            }
            stringData = result;
        }
        var ret = await ConfigDbHandler.AddBatchServers(stringData, _config.SubIndexId, false);
        if (ret > 0)
        {
            await RefreshSubscriptions();
            await RefreshServersDispatcherAsync();
            NoticeManager.Instance.Enqueue(string.Format(ResUI.SuccessfullyImportedServerViaClipboard, ret));
        }
        else if (notifyFailure)
        {
            NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
        }
        return ret;
    }

    public async Task AddServerViaScanAsync()
    {
        var result = await ScanScreenInteraction.HandleSafe(RxVoid.Default);
        await ScanScreenResult(result);
    }

    public async Task ScanScreenResult(byte[]? bytes)
    {
        var result = QRCodeUtils.ParseBarcode(bytes);
        await AddScanResultAsync(result);
    }

    public async Task AddServerViaImageAsync()
    {
        var imageFileName = await BrowseImageFileInteraction.HandleSafe(RxVoid.Default);
        await ScanImageResult(imageFileName);
    }

    public async Task ScanImageResult(string fileName)
    {
        if (fileName.IsNullOrEmpty())
        {
            return;
        }

        var result = QRCodeUtils.ParseBarcode(fileName);
        await AddScanResultAsync(result);
    }

    private async Task AddScanResultAsync(string? result)
    {
        if (result.IsNullOrEmpty())
        {
            NoticeManager.Instance.Enqueue(ResUI.NoValidQRcodeFound);
        }
        else
        {
            var ret = await ConfigDbHandler.AddBatchServers(result, _config.SubIndexId, false);
            if (ret > 0)
            {
                await RefreshSubscriptions();
                await RefreshServersDispatcherAsync();
                NoticeManager.Instance.Enqueue(ResUI.SuccessfullyImportedServerViaScan);
            }
            else
            {
                NoticeManager.Instance.Enqueue(ResUI.OperationFailed);
            }
        }
    }

    #endregion Add Servers

    #region Subscription

    private async Task SubSettingAsync()
    {
        var subSettingViewModel = new SubSettingViewModel();
        if (await AppManager.Instance.WindowDialog.ShowDialogAsync(subSettingViewModel) == true)
        {
            await RefreshSubscriptions();
        }
    }

    public async Task UpdateSubscriptionProcess(string subId, bool blProxy)
    {
        await Task.Run(async () =>
        {
            var handler = new SubscriptionHandler(_config, blProxy, UpdateTaskHandler);
            await handler.UpdateProcess(subId);
        });
    }

    #endregion Subscription

    #region Setting

    /// <summary>V2pn: Settings on the local proxy page, from "Change port" when the port is taken.</summary>
    public Task OpenLocalPortSettingAsync() => OptionSettingAsync(startPage: 1);

    public Task SearchSettingsAsync(string query) => OptionSettingAsync(search: query);

    /// <summary>V2pn: asks whether connections may be interrupted while work protection is on; the window sets it.</summary>
    public Func<Task<bool>>? ConfirmInterruption { get; set; }

    // V2pn: rules and DNS are read when a connection starts, so under work protection they are saved and wait for the next one.
    private async Task ReloadUnlessProtectedAsync()
    {
        if (V2pnWorkGuard.Active && CoreManager.Instance.IsConnectionAlive)
        {
            V2pnWorkGuard.MarkPending();
            V2pnHistory.Note("deferred");
            NoticeManager.Instance.SendMessageAndEnqueue(V2pnWorkGuard.Warning);
            return;
        }
        await Reload();
    }

    private async Task OptionSettingAsync(int startPage = 0, string? search = null)
    {
        var settingViewModel = new OptionSettingViewModel { StartPage = startPage, SearchText = search, ConfirmInterruption = ConfirmInterruption, SetAlwaysOn = SetAlwaysOnAsync };
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(settingViewModel);
        if (ret == true)
        {
            MainGirdOrientation = _config.UiItem.MainGirdOrientation;
            RxSchedulers.MainThreadScheduler.Schedule(async () =>
            {
                await StatusBarViewModel.InboundDisplayStatus();
            });
            await Reload();
        }
    }

    private async Task RoutingSettingAsync()
    {
        var routingSettingViewModel = new RoutingSettingViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(routingSettingViewModel);
        if (ret == true)
        {
            await ConfigDbHandler.InitBuiltinRouting();
            RxSchedulers.MainThreadScheduler.Schedule(async () =>
            {
                await StatusBarViewModel.RefreshRoutingsMenu();
            });
            await ReloadUnlessProtectedAsync();
        }
    }

    private async Task DNSSettingAsync()
    {
        var dnsSettingViewModel = new DNSSettingViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(dnsSettingViewModel);
        if (ret == true)
        {
            await ReloadUnlessProtectedAsync();
        }
    }

    private async Task FullConfigTemplateAsync()
    {
        var fullConfigTemplateViewModel = new FullConfigTemplateViewModel();
        var ret = await AppManager.Instance.WindowDialog.ShowDialogAsync(fullConfigTemplateViewModel);
        if (ret == true)
        {
            await ReloadUnlessProtectedAsync();
        }
    }

    private async Task ClearServerStatistics()
    {
        await StatisticsManager.Instance.ClearAllServerStatistics();
        await RefreshServersDispatcherAsync();
    }

    private async Task OpenTheFileLocation()
    {
        var path = Utils.StartupPath();
        if (Utils.IsWindows())
        {
            ProcUtils.ProcessStart(path);
        }
        else if (Utils.IsLinux())
        {
            ProcUtils.ProcessStart("xdg-open", path);
        }
        else if (Utils.IsMacOS())
        {
            ProcUtils.ProcessStart("open", path);
        }
        await Task.CompletedTask;
    }

    #endregion Setting

    #region core job

    // V2pn: every request counts, so one that comes while a reload runs is never lost (a plain flag set after the
    // running reload had read it was: a subscription update with new keys could leave the core on the old ones).
    private readonly V2pnReloadGate _reloadGate = new();

    // V2pn: V2pnSubUpdate.ConnectionKey of the server the running core was started with.
    private string? _runningConnectionKey;

    private async Task<bool> RunningConnectionUnchangedAsync()
    {
        if (_runningConnectionKey == null || !CoreManager.Instance.IsCoreAlive)
        {
            return false;
        }
        var current = await ConfigDbQuery.GetProfileItem(_config.IndexId);
        return await V2pnSubUpdate.ConnectionKey(current) == _runningConnectionKey;
    }

    /// <summary>
    /// V2pn: the Windows proxy is set only while a core serves it. When the core cannot start, or keeps
    /// dying, V2pn switches itself off the way the Disconnect button does (which clears the proxy if it is
    /// V2pn's own) and keeps the reason on screen. Leaving the proxy on a dead port cuts the internet;
    /// showing "connected" over it is the complaint every client of this kind gets.
    /// </summary>
    private async Task StopAfterFailureAsync(EV2pnFailure failure, string? detail = null, V2pnCoreError? error = null)
    {
        StatusBarViewModel.InvalidateAvailability();
        // With the kill switch the internet stays closed instead (V2pnKillSwitch): the VPN-mode block stays in place,
        // or the system proxy stays on V2pn's port with no core behind it. Disconnect or a new connection ends it.
        var request = _reloadGate.Requests;
        var target = StatusBarViewModel.CaptureAvailabilityTarget();
        bool Current() => request == _reloadGate.Requests && target == StatusBarViewModel.CaptureAvailabilityTarget();
        var cause = V2pnCoreWatch.ObservedCause;
        var action = await Task.Run(() => V2pnKillSwitch.StopFailedAsync(_config, cause, Current,
            () =>
            {
                V2pnKillSwitch.Sync(_config);
                return V2pnKillSwitch.CanHold(_config, cause);
            },
            () => CoreManager.Instance.CoreStop(),
            () => V2pnKillSwitch.IsProxyPortFreeAsync(target.Port),
            async () =>
            {
                var applied = await SysProxyHandler.UpdateSysProxy(_config, false);
                if (Current() && applied) V2pnKillSwitch.Sync(_config);
                return applied;
            }));
        if (action == V2pnKillSwitch.FailureAction.Superseded || !Current()) return;
        if (action == V2pnKillSwitch.FailureAction.PortBusy && cause != EV2pnFailureCause.PortBusy)
        {
            V2pnCoreWatch.OwnPortBusy = V2pnPortOwner.Find(target.Port)?.IsFrom(Utils.GetBinPath(string.Empty)) == true;
            detail = string.Format(V2pnCoreWatch.OwnPortBusy ? ResUI.MsgV2pnOwnPortBusy : ResUI.MsgV2pnLocalPortBusy, target.Port);
            V2pnCoreWatch.NoteProblem(detail, EV2pnFailureCause.PortBusy);
        }
        var hold = action == V2pnKillSwitch.FailureAction.Holding;
        V2pnKillSwitch.SetHolding(hold);
        V2pnCoreWatch.MarkFailed(failure, detail, error);
        if (V2pnAlwaysOn.Keeping(_config))
        {
            // Not given up: the supervisor of the always-connected mode finds what does start (V2pnAlwaysOnSupervisor).
            // With the kill switch on, the internet stays closed until then.
            Logging.SaveLog($"V2pn always on: the connection failed ({failure}{(hold ? ", held by the kill switch" : string.Empty)}), going on: {V2pnCoreWatch.FailureDetail}");
            if (!_alwaysOnActs)
            {
                _alwaysOn?.Nudge();
            }
            return;
        }
        if (hold)
        {
            Logging.SaveLog($"V2pn: the connection failed ({failure}) and the kill switch holds the internet closed: {V2pnCoreWatch.FailureDetail}");
            return;
        }
        Logging.SaveLog($"V2pn: switched off after a failure ({failure}): {V2pnCoreWatch.FailureDetail}");
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            if (!Current()) return;
            if (StatusBarViewModel.EnableTun)
            {
                StatusBarViewModel.EnableTun = false;
            }
            StatusBarViewModel.SystemProxySelected = (int)ESysProxyType.ForcedClear;
        });
    }

    private async Task OnCoreExitedAsync(int exitCode)
    {
        try
        {
            // A reload in flight restarts or checks the core itself; look again once it is done.
            await _reloadGate.WhenIdleAsync();
            var requestsAtExit = _reloadGate.Requests;
            // The helper core (the tunnel's) counts: with the main core alive and the helper gone the connection is
            // not the one that was asked for, and this returned as if nothing had happened.
            if (V2pnConnection.IsOff(_config)
                || CoreManager.Instance.IsConnectionAlive
                || !V2pnCoreWatch.TryBeginRestart(out var delay))
            {
                return;
            }

            bool StillRecovering() => requestsAtExit == _reloadGate.Requests
                && V2pnCoreWatch.State == EV2pnCoreState.Restarting
                && !V2pnConnection.IsOff(_config) && !CoreManager.Instance.IsConnectionAlive;

            if (delay == null)
            {
                var error = await CoreManager.Instance.ReadCoreErrorAsync();
                if (StillRecovering())
                {
                    await StopAfterFailureAsync(EV2pnFailure.KeepsStopping, $"exit code {exitCode}", error);
                }
                return;
            }

            StatusBarViewModel.InvalidateAvailability();
            NoticeManager.Instance.SendMessageEx($"V2pn: the core stopped (exit code {exitCode}); restarting in {delay.Value.TotalSeconds:0} s");
            await Task.Delay(delay.Value);
            if (StillRecovering() && _reloadGate.TryRequestRecovery(requestsAtExit))
            {
                // The gate already counted this request atomically. Reload() would count it twice.
                await _reloadGate.RunAsync(ReloadOnceAsync, ex => Logging.SaveLog(nameof(Reload), ex));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(OnCoreExitedAsync), ex);
        }
    }

    public async Task Reload()
    {
        // The stale result goes at once, even when the request only queues behind a reload that is running.
        StatusBarViewModel.InvalidateAvailability();
        // If a reload is running, it goes once more for this request (V2pnReloadGate).
        _reloadGate.Request();
        await _reloadGate.RunAsync(ReloadOnceAsync, ex => Logging.SaveLog(nameof(Reload), ex));
        if (!_alwaysOnActs)
        {
            // Connected, disconnected or another server: the always-connected mode takes notice at once.
            _alwaysOn?.Nudge();
        }
    }

    private async Task ReloadOnceAsync()
    {
        var request = _reloadGate.Requests;
        var availabilityGeneration = StatusBarViewModel.InvalidateAvailability();
        if (DesignMode)
        {
            return;
        }

        try
        {
            SetReloadEnabled(false);
            _runningConnectionKey = null;
            _runningBindInterface = null;

            RxSchedulers.MainThreadScheduler.Schedule(() =>
            {
                if (TabMainSelectedIndex < 0)
                {
                    TabMainSelectedIndex = 0;
                }
            });
            // V2pn: disconnected means off, not "still proxying on the local port". Checked before the
            // server lookup so Disconnect stops the core even when no server is selected.
            var disconnected = V2pnConnection.IsOff(_config);
            var profileItem = disconnected ? null : await ConfigTextHandler.GetDefaultServer();
            if (profileItem == null)
            {
                if (disconnected && V2pnCoreWatch.Failure == EV2pnFailure.None)
                {
                    V2pnHistory.Note("off");
                }
                // V2pn: no servers means off. Pointing Windows at a port no core listens on would cut the
                // internet while the UI says Unprotected. forceDisable leaves "keep system settings" alone.
                await Task.Run(async () =>
                {
                    try
                    {
                        await CoreManager.Instance.CoreStop();
                        await SysProxyHandler.UpdateSysProxy(_config, !disconnected);
                    }
                    finally
                    {
                        V2pnKillSwitch.Release();
                    }
                });
                V2pnCoreWatch.MarkStopped();
                return;
            }
            var availabilityTarget = StatusBarViewModel.CaptureAvailabilityTarget();
            V2pnHistory.Note("start");
            V2pnCoreWatch.MarkStarting();
            var allResult = await CoreConfigContextBuilder.BuildAll(_config, profileItem);
            NoticeManager.Instance.NotifyValidatorResult(allResult.CombinedValidatorResult);

            var context = allResult.MainResult.Context;
            AvailabilityProbeEndpoint? probe = null;
            if (context.Node.ConfigType != EConfigType.Custom && context.FullConfigTemplate is not { Enabled: true })
            {
                try
                {
                    probe = AvailabilityProbeEndpoint.Create() with { Routes = V2pnOwnRoutes.Users(context) };
                }
                catch (System.Net.Sockets.SocketException ex)
                {
                    Logging.SaveLog("Availability probe port", ex);
                }
            }
            var manager = CoreManager.Instance;
            var helper = allResult.PreSocksResult?.Context;
            var scope = V2pnPreparedConnection.Policy(_config, context, helper);
            var known = manager.Fallback(scope);
            var candidate = allResult.Success
                ? await Task.Run(() => manager.PrepareAsync(context with { AvailabilityProbe = probe }, helper, scope))
                : null;
            if (request != _reloadGate.Requests)
            {
                return;
            }
            // A rejected server selection has not touched the live connection yet. Re-select the still
            // running server, but only when it is still in the database with exactly the same policy.
            var retainedSelection = false;
            if (candidate == null && known == null &&
                manager.RunningVerified is { ProfileId: { Length: > 0 } previousId } previous &&
                previousId != profileItem.IndexId && availabilityTarget == StatusBarViewModel.CaptureAvailabilityTarget() &&
                await ConfigDbQuery.GetProfileItem(previousId) is { } previousItem &&
                JsonUtils.DeepCopy(_config) is { } before)
            {
                before.IndexId = previousId;
                var prior = await CoreConfigContextBuilder.BuildAll(before, previousItem);
                if (prior.Success && previous.Compatible(V2pnPreparedConnection.Policy(before,
                        prior.MainResult.Context, prior.PreSocksResult?.Context)) &&
                    previous.ConnectionKey != null && previous.ConnectionKey == await V2pnSubUpdate.ConnectionKey(previousItem) &&
                    manager.IsRunning(previous) && request == _reloadGate.Requests &&
                    availabilityTarget == StatusBarViewModel.CaptureAvailabilityTarget() && !V2pnConnection.IsOff(_config))
                {
                    await ConfigTextHandler.SetDefaultServerIndex(previousId);
                    await RefreshServersDispatcherAsync();
                    profileItem = previousItem;
                    availabilityTarget = availabilityTarget with { ProfileId = previousId };
                    known = previous;
                    retainedSelection = true;
                }
            }
            if (request != _reloadGate.Requests)
            {
                return;
            }
            bool MayRestore() => known != null && request == _reloadGate.Requests &&
                !V2pnConnection.IsOff(_config) && availabilityTarget == StatusBarViewModel.CaptureAvailabilityTarget() &&
                (retainedSelection ? manager.IsRunning(known) :
                    known.Compatible(V2pnPreparedConnection.Policy(_config, context, helper)));
            if (candidate == null && !MayRestore())
            {
                V2pnHistory.Note("failed");
                await StopAfterFailureAsync(EV2pnFailure.StartFailed,
                    allResult.CombinedValidatorResult?.Errors?.FirstOrDefault());
                return;
            }
            var plan = candidate ?? known!;
            var loaded = EV2pnCoreLoad.MainFailed;
            async Task ActivateAsync(V2pnPreparedConnection prepared)
            {
                if (ReferenceEquals(prepared, known) && manager.IsRunning(prepared))
                {
                    // Validation failed without touching the old process. Keep every existing session.
                    loaded = EV2pnCoreLoad.Started;
                    return;
                }
                // The VPN-mode block goes up before the core starts: nothing leaves directly while the tunnel comes up.
                V2pnKillSwitch.Sync(_config);
                if (availabilityTarget.Tun && _config.TunModeItem.EnableTun
                    && _config.SystemProxyItem.SysProxyType == ESysProxyType.ForcedClear)
                {
                    await SysProxyHandler.UpdateSysProxy(_config, true);
                }
                try
                {
                    loaded = await LoadCoreWithRetryAsync(prepared, request);
                }
                catch (Exception ex)
                {
                    // A record no core can be made for (no core of its type, a broken field) used to end the reload
                    // here with an exception nobody saw, and V2pn stayed "starting". It is a failed start like any other.
                    Logging.SaveLog(nameof(Reload), ex);
                    V2pnCoreWatch.NoteProblem(ex.Message);
                    loaded = EV2pnCoreLoad.MainFailed;
                }
                // V2pn: a core that is not running gets no system proxy; a second look after the pause
                // catches a core that started and exited at once (a config it rejects).
                if (loaded == EV2pnCoreLoad.Started && CoreManager.Instance.IsConnectionAlive)
                {
                    if (prepared.UsesTunnel)
                    {
                        // The tunnel's adapter comes up during this second, and what follows (the VPN block, the check)
                        // counts on it being there.
                        await SysProxyHandler.UpdateSysProxy(_config, false);
                        await Task.Delay(1000);
                    }
                    // v2rayN pointed Windows at the port and paused a whole second; Windows is now pointed at it once the
                    // core is up (CoreManager.WaitUntilUpAsync), so programs are not sent to a port that does not answer yet.
                    else if (await CoreManager.Instance.WaitUntilUpAsync())
                    {
                        await SysProxyHandler.UpdateSysProxy(_config, false);
                    }
                }
            }
            await Task.Run(() => ActivateAsync(plan));
            if (candidate != null && loaded != EV2pnCoreLoad.PortBusy &&
                (loaded != EV2pnCoreLoad.Started || !manager.IsConnectionAlive) && MayRestore())
            {
                plan = known!;
                await Task.Run(() => ActivateAsync(plan));
            }
            if (request != _reloadGate.Requests)
            {
                return;
            }
            // V2pn: only a start that ran everything asked for is a connection. A config that was not built (the old
            // core, if any, kept running) and a helper core that did not start (the main one did) used to pass for
            // one, with the new server shown as connected.
            if (loaded != EV2pnCoreLoad.Started || !CoreManager.Instance.IsConnectionAlive)
            {
                Logging.SaveLog($"V2pn: the connection did not start ({loaded})");
                V2pnHistory.Note("failed");
                await StopAfterFailureAsync(EV2pnFailure.StartFailed, error: await CoreManager.Instance.ReadCoreErrorAsync());
                return;
            }
            var restored = ReferenceEquals(plan, known);
            if (restored)
            {
                V2pnHistory.Note("fallback");
                var fallbackMessage = retainedSelection ? ResUI.MsgV2pnPreviousServer : ResUI.MsgV2pnFallback;
                NoticeManager.Instance.Enqueue(fallbackMessage);
                NoticeManager.Instance.SendMessageEx(fallbackMessage);
            }
            else
            {
                // AUTO must be free to recover on a different adapter.
                if (context.Node.ConfigType != EConfigType.Custom && context.FullConfigTemplate is not { Enabled: true }
                    && !NetworkUtils.IsAutoBindInterface(_config.CoreBasicItem.BindInterface))
                {
                    plan.BindInterface = context.AppConfig.CoreBasicItem.BindInterface;
                }
                plan.ConnectionKey = await V2pnSubUpdate.ConnectionKey(profileItem);
            }
            _runningBindInterface = plan.BindInterface;
            _runningConnectionKey = plan.ConnectionKey;
            V2pnWorkGuard.MarkPending(false);
            probe = plan.Probe;
            V2pnKillSwitch.SetHolding(false);
            V2pnCoreWatch.MarkRunning();
            V2pnRunTrail.Phase("core started");
            // The tunnel adapter is up now; the block lets traffic through it by the adapter as well as by address.
            await Task.Run(() => V2pnKillSwitch.Sync(_config));
            RxSchedulers.MainThreadScheduler.Schedule(async () =>
            {
                if (availabilityTarget.ProfileId != profileItem.IndexId
                    || !StatusBarViewModel.SetAvailabilityReady(availabilityGeneration, availabilityTarget, probe))
                {
                    return;
                }
                var result = await StatusBarViewModel.TestServerAvailability();
                if (result == null || profileItem.IndexId.IsNullOrEmpty())
                {
                    return;
                }
                if (result.IsAvailable)
                {
                    V2pnRunTrail.Phase("connection verified");
                    V2pnRunTrail.LogPhases();
                }

                await ProfilesViewModel.SetSpeedTestResult(new()
                {
                    IndexId = profileItem.IndexId,
                    IpInfo = result.Ip,
                    Delay = result.IsAvailable ? result.Time.ToString() : null
                });
                if (!restored)
                {
                    _ = Task.Run(() => AfterAvailabilityAsync(profileItem, result));
                }
            });

            var showClashUI = AppManager.Instance.IsRunningCore(ECoreType.sing_box);
            if (showClashUI)
            {
                //await Observable.Start(async () =>
                //{
                //    await ClashProxiesViewModel.ProxiesReload();
                //}, RxSchedulers.MainThreadScheduler);
                await Signal.FromAsync(async () =>
                    {
                        await ClashProxiesViewModel.ProxiesReload();
                        return RxVoid.Default;
                    }).SubscribeOn(RxSchedulers.MainThreadScheduler)
                    .ToTask();
            }

            ReloadResult(showClashUI);
        }
        finally
        {
            SetReloadEnabled(true);
        }
    }

    private void ReloadResult(bool showClashUI)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() =>
        {
            ShowClashUI = showClashUI;
            if (!showClashUI || TabMainSelectedIndex < 0)
            {
                TabMainSelectedIndex = 0;
            }
        });
    }

    private void SetReloadEnabled(bool enabled)
    {
        RxSchedulers.MainThreadScheduler.Schedule(() => BlReloadEnabled = enabled);
    }

    // V2pn: a busy local port right after our own core was stopped is usually that core still going down, not another
    // program. Two more tries (after 2 s and after 4 more) cost nothing when it is another program, and spare a switch-off
    // that the person had to undo by hand when it was not.
    private static readonly TimeSpan[] PortRetryPauses = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4)];

    private async Task<EV2pnCoreLoad> LoadCoreWithRetryAsync(V2pnPreparedConnection plan, long request)
    {
        var loaded = await CoreManager.Instance.LoadPreparedAsync(plan);
        foreach (var pause in PortRetryPauses)
        {
            if (loaded != EV2pnCoreLoad.PortBusy || V2pnConnection.IsOff(_config) || request != _reloadGate.Requests)
            {
                break;
            }
            Logging.SaveLog($"V2pn: the local port is still held; starting the core again in {pause.TotalSeconds:0} s");
            await Task.Delay(pause);
            if (V2pnConnection.IsOff(_config) || request != _reloadGate.Requests)
            {
                break;
            }
            loaded = await CoreManager.Instance.LoadPreparedAsync(plan);
        }
        // A driver or the OS may still be releasing the socket after process exit. Wait once more for
        // this exact port; never change the address LAN clients use, or kill a new process that took it.
        if (loaded == EV2pnCoreLoad.PortBusy && V2pnCoreWatch.OwnPortBusy)
        {
            var port = AppManager.Instance.GetLocalPort(EInboundProtocol.socks);
            for (var i = 0; i < 15 && request == _reloadGate.Requests && !V2pnConnection.IsOff(_config); i++)
            {
                await Task.Delay(1000);
                if (!V2pnConnection.LocalPortBusy(port) && request == _reloadGate.Requests && !V2pnConnection.IsOff(_config))
                {
                    return await CoreManager.Instance.LoadPreparedAsync(plan);
                }
            }
        }
        return loaded;
    }

    #endregion core job

    #region Presets

    public async Task ApplyRegionalPreset(EPresetType type)
    {
        if (CoreManager.Instance.IsConnectionAlive && V2pnWorkGuard.WarnIfActive()) return;
        await ConfigDbHandler.ApplyRegionalPreset(type);
        await ConfigDbHandler.InitRouting();
        RxSchedulers.MainThreadScheduler.Schedule(async () =>
        {
            await StatusBarViewModel.RefreshRoutingsMenu();
        });

        await ConfigTextHandler.SaveConfig();
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck();
        await new UpdateService(downloadService, _config, UpdateTaskHandler).UpdateGeoFileAll();
        await Reload();
    }

    /// <summary>
    /// Switches geo files, rule templates and DNS to the Russian sources and downloads the files,
    /// without reloading the core (the caller selects a routing next, which reloads it).
    /// False when the geo files did not arrive: the previous sources are back, so a retry downloads again.
    /// </summary>
    public async Task<bool> UseRussianSourcesAsync()
    {
        var before = await V2pnRussianSources.TakeAsync(_config);
        await ConfigDbHandler.ApplyRegionalPreset(EPresetType.Russia);
        await ConfigDbHandler.InitRouting();
        await ConfigTextHandler.SaveConfig();
        // Messages only: a "success" here would restart the core right before the routing switch restarts it again.
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck();
        await new UpdateService(downloadService, _config, (_, msg) => UpdateTaskHandler(false, msg)).UpdateGeoFileAll();
        if (V2pnRussianSources.FilesRefreshed(before.Files))
        {
            return true;
        }
        await V2pnRussianSources.RestoreAsync(_config, before);
        await ConfigTextHandler.SaveConfig();
        return false;
    }

    /// <summary>
    /// V2pn: downloads the lists again and touches nothing else of the settings, unlike a change of the preset.
    /// <paramref name="russian"/>: from the source that has the lists of the Russian modes, kept when they arrived.
    /// </summary>
    public async Task<bool> DownloadRuleListsAsync(bool russian = false)
    {
        var files = V2pnRussianSources.StampFiles(V2pnRussianSources.GeoFiles());
        var source = _config.ConstItem.GeoSourceUrl;
        if (russian)
        {
            _config.ConstItem.GeoSourceUrl = Global.GeoFilesSources[1];
        }
        using var downloadService = await DownloadService.CreateDownloadServiceWithCheck();
        await new UpdateService(downloadService, _config, (_, msg) => UpdateTaskHandler(false, msg)).UpdateGeoFileAll();
        if (!V2pnRussianSources.FilesRefreshed(files))
        {
            _config.ConstItem.GeoSourceUrl = source;
            return false;
        }
        await ConfigTextHandler.SaveConfig();
        return true;
    }

    #endregion Presets
}

using System.Text.RegularExpressions;
using Avalonia.Data.Converters;
using v2rayN.Desktop.Common;

namespace v2rayN.Desktop.Views;

public partial class CheckUpdateView : ReactiveUserControl<CheckUpdateViewModel>
{
    /// <summary>What each updatable part is called for a person, instead of its core type name.</summary>
    public static readonly FuncValueConverter<string?, string> PartName = new(name => name switch
    {
        nameof(ECoreType.v2rayN) => L.TlUpdApp,
        nameof(ECoreType.Xray) => L.TlUpdXray,
        nameof(ECoreType.mihomo) => L.TlUpdMihomo,
        nameof(ECoreType.sing_box) => L.TlUpdSingBox,
        "GeoFiles" => L.TlUpdGeo,
        _ => name ?? string.Empty,
    });

    /// <summary>A part's state in a few words, from the message v2rayN writes into the row (values: Remarks, IsGeoFile).</summary>
    public static readonly FuncMultiValueConverter<object?, string> PartState = new(values =>
    {
        var list = values.ToList();
        var remarks = list.ElementAtOrDefault(0) as string;
        var geo = list.ElementAtOrDefault(1) is true;
        return Describe(remarks) ?? (geo ? L.UpdGeoAlways : L.UpdIdle);
    });

    /// <summary>A newer version was found: the row says so in stronger text.</summary>
    public static readonly FuncValueConverter<string?, bool> IsNews = new(HasNews);

    private static bool HasNews(string? remarks) => !remarks.IsNullOrEmpty() && NewsPattern.IsMatch(remarks);

    private static readonly Regex NewsPattern = FromFormat(ResUI.MsgCheckUpdateHasNewVersion);
    private static readonly Regex LatestPattern = FromFormat(ResUI.IsLatestCore);

    /// <summary>A regex that reads {0} and {1} back out of a text made by string.Format.</summary>
    private static Regex FromFormat(string format) => new(
        "^" + Regex.Escape(format).Replace(@"\{0}", "(?<a>.+?)").Replace(@"\{1}", "(?<v>.+?)") + "$",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);

    /// <summary>
    /// v2rayN fills every row with "Check Update" until there is news, writes "..." while it works, and its own
    /// sentences after; here they become short states. Null means "nothing to say", so the row shows its default.
    /// </summary>
    private static string? Describe(string? remarks)
    {
        if (remarks.IsNullOrEmpty() || remarks == ResUI.menuCheckUpdate || remarks.Contains(ResUI.MsgNotSupport, StringComparison.Ordinal))
        {
            return null;
        }
        if (remarks == "...")
        {
            return L.UpdPartChecking;
        }
        if (NewsPattern.Match(remarks) is { Success: true } news)
        {
            return string.Format(L.UpdAvailable, Bare(news.Groups["v"].Value));
        }
        if (LatestPattern.Match(remarks) is { Success: true } latest)
        {
            return string.Format(L.UpdPartLatest, Bare(latest.Groups["v"].Value));
        }
        if (remarks == ResUI.MsgUpdateV2rayCoreSuccessfully || remarks == ResUI.MsgUpdateV2rayCoreSuccessfullyMore || remarks == ResUI.OperationSuccess)
        {
            return L.UpdPartUpdated;
        }
        // Progress and errors: v2rayN's own words, with the app called by its name here.
        return remarks.Replace("v2rayN", L.AppName, StringComparison.Ordinal);
    }

    /// <summary>"v26.11.9" reads as "26.11.9", the way V2pn's own version is written.</summary>
    private static string Bare(string version) => version.Trim().TrimStart('v', 'V');

    // The cores are looked at by themselves when the window opens, at most this often (GitHub counts the requests).
    private static readonly TimeSpan PartsCheckEvery = TimeSpan.FromHours(1);
    private static DateTime _partsCheckedAt = DateTime.MinValue;

    private readonly Config _config = ConfigTextHandler.Config;
    private readonly V2pnAppUpdater _updater = V2pnAppUpdater.Instance;
    private readonly V2pnDevBuild _dev = V2pnDevBuild.Instance;
    private string? _backError;

    public CheckUpdateView()
    {
        InitializeComponent();
        btnCloseDialog.Click += (_, _) => DesktopDialog.Close(this);
        btnRestorePoints.Content = MainWindow.Txt("Версии библиотек и откат настроек","Library versions and restore points");
        btnRestorePoints.Click += (_,_) =>
        {
            if (DesktopDialog.MainWindow is not MainWindow main) return;
            DesktopDialog.Close(this);
            Dispatcher.UIThread.Post(()=>_ = main.OpenActivityAsync(4));
        };

        cardApp.IsVisible = _updater.Supported;
        togAutoUpdate.IsChecked = AppUpdates.Auto(_config);
        // winget replaces a copy it installed; there is nothing to download here.
        rowAutoUpdate.IsVisible = !_updater.ByWinGet;
        togAutoUpdate.IsCheckedChanged += async (_, _) =>
        {
            _config.UiItem.V2pnAutoUpdate = togAutoUpdate.IsChecked == true;
            await ConfigTextHandler.SaveConfig();
        };
        // One switch for betas: V2pn's beta channel and the cores that publish betas (Xray). winget offers V2pn's releases only.
        txtBetaHint.Text = _updater.ByWinGet ? L.UpdBetaCoresHint : L.UpdBetaAllHint;
        togBeta.IsChecked = _config.UiItem.V2pnBeta;
        togBeta.IsCheckedChanged += async (_, _) =>
        {
            _config.UiItem.V2pnBeta = togBeta.IsChecked == true;
            ApplyCoreBetas();
            await ConfigTextHandler.SaveConfig();
            // Turned on, the beta channel is asked at once; turned off, a beta already downloaded is dropped.
            await AppUpdates.CheckAsync(_config);
        };
        rowReportFailures.IsVisible = !_updater.ByWinGet;
        togReportFailures.IsChecked = _config.UiItem.V2pnReportUpdateFailures;
        togReportFailures.IsCheckedChanged += async (_, _) =>
        {
            _config.UiItem.V2pnReportUpdateFailures = togReportFailures.IsChecked == true;
            await ConfigTextHandler.SaveConfig();
        };
        btnAppAction.Click += async (_, _) => await OnAppActionAsync();
        btnWhatsNew.Click += (_, _) => ExternalLink.Open($"{V2pnInfo.ReleasesUrl}/tag/v{_updater.LatestVersion}");

        panelDev.IsVisible = V2pnDevBuild.Supported;
        togDevMode.IsChecked = _config.UiItem.V2pnDevMode;
        togDevMode.IsCheckedChanged += async (_, _) =>
        {
            _config.UiItem.V2pnDevMode = togDevMode.IsChecked == true;
            await ConfigTextHandler.SaveConfig();
            RefreshDev();
        };
        btnDevSource.Click += async (_, _) => await ChooseSourceAsync();
        btnDevBuild.Click += async (_, _) => await OnDevBuildAsync();
        btnDevLog.Click += (_, _) => OpenDevLog();
        btnDevRelease.Click += async (_, _) => await OnBackToReleaseAsync();

        btnMore.Click += (_, _) =>
        {
            ShowMore(!cardMore.IsVisible);
            if (cardMore.IsVisible)
            {
                // Opened below the fold: scroll to what was asked for.
                Dispatcher.UIThread.Post(() => cardMore.BringIntoView(), DispatcherPriority.Background);
            }
        };
        ShowMore(false);

        this.WhenActivated(disposables =>
        {
            this.OneWayBind(ViewModel, vm => vm.CheckUpdateModels, v => v.lstCheckUpdates.ItemsSource).DisposeWith(disposables);

            this.Bind(ViewModel, vm => vm.EnableUpdateViaProxy, v => v.togEnableUpdateViaProxy.IsChecked).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.CheckOnlyCmd, v => v.btnCheckOnly).DisposeWith(disposables);
            this.BindCommand(ViewModel, vm => vm.CheckUpdateCmd, v => v.btnCheckUpdate).DisposeWith(disposables);

            if (ViewModel is { } vm)
            {
                // The rows are made again when v2rayN hears of news; each new set follows the beta switch.
                void OnRows(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
                {
                    ApplyCoreBetas();
                    WatchRows(vm);
                }
                vm.CheckUpdateModels.CollectionChanged += OnRows;
                new ActionDisposable(() =>
                {
                    vm.CheckUpdateModels.CollectionChanged -= OnRows;
                    UnwatchRows();
                }).DisposeWith(disposables);
                ApplyCoreBetas();
                WatchRows(vm);

                // A check and an update write into the same rows: one at a time.
                vm.CheckOnlyCmd.IsExecuting
                    .CombineLatest(vm.CheckUpdateCmd.IsExecuting, (checking, updating) => (checking, updating))
                    .ObserveOn(RxSchedulers.MainThreadScheduler)
                    .Subscribe(state =>
                    {
                        _partsBusy = state.checking || state.updating;
                        if (_partsBusy)
                        {
                            _partsCheckedAt = DateTime.UtcNow;
                        }
                        RefreshUpdateButton();
                    })
                    .DisposeWith(disposables);

                // Whether there is anything to update is the first question here, so the cores answer it on their own.
                if (OffscreenMode.TestScale == null && !_partsBusy && CanCheckCores && DateTime.UtcNow - _partsCheckedAt > PartsCheckEvery)
                {
                    _partsCheckedAt = DateTime.UtcNow;
                    vm.CheckOnlyCmd.Execute().Subscribe(_ => { }, _ => { });
                }
            }

            _updater.WhenAnyValue(u => u.State, u => u.LatestVersion, u => u.Progress)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ =>
                {
                    RefreshApp();
                    RefreshDev();
                })
                .DisposeWith(disposables);

            _dev.WhenAnyValue(d => d.State, d => d.Step, d => d.Error)
                .ObserveOn(RxSchedulers.MainThreadScheduler)
                .Subscribe(_ => RefreshDev())
                .DisposeWith(disposables);

            // Opening the window is a good moment to look, unless a look is already under way or done.
            if (OffscreenMode.TestScale == null && _updater.State is EV2pnUpdateState.Idle or EV2pnUpdateState.Failed)
            {
                _ = AppUpdates.CheckAsync(_config);
            }
        });
    }

    /// <summary>The beta switch also covers the cores that publish betas; v2rayN saves the choice with the next check.</summary>
    private void ApplyCoreBetas()
    {
        var on = _config.UiItem.V2pnBeta;
        var models = ViewModel?.CheckUpdateModels.ToList() ?? [];
        foreach (var model in models.Where(m => m.ShowCheckPreRelease))
        {
            model.IsCheckPreRelease = on;
        }
        if (models.Count > 0)
        {
            _config.CheckUpdateItem.CheckPreReleaseCoreTypes = models.Where(m => m.IsCheckPreRelease).Select(m => m.CoreTypeForStorage).ToList();
        }
    }

    private readonly List<CheckUpdateModel> _watchedRows = [];

    /// <summary>Follows each row's state, so "Update" stands out while a row has a newer version to offer.</summary>
    private void WatchRows(CheckUpdateViewModel vm)
    {
        UnwatchRows();
        _watchedRows.AddRange(vm.CheckUpdateModels);
        foreach (var row in _watchedRows)
        {
            row.PropertyChanged += OnRowChanged;
        }
        RefreshUpdateButton();
    }

    private void UnwatchRows()
    {
        foreach (var row in _watchedRows)
        {
            row.PropertyChanged -= OnRowChanged;
        }
        _watchedRows.Clear();
    }

    private void OnRowChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CheckUpdateModel.Remarks) or nameof(CheckUpdateModel.IsSelected))
        {
            Dispatcher.UIThread.Post(RefreshUpdateButton);
        }
    }

    private bool _partsBusy;
    private bool CanCheckCores => _watchedRows.Any(r => r.IsSelected == true && !r.IsGeoFile);

    private void RefreshUpdateButton()
    {
        // Lists can be downloaded but have no version to check.
        lstCheckUpdates.IsEnabled = !_partsBusy;
        btnCheckOnly.IsEnabled = !_partsBusy && CanCheckCores;
        btnCheckUpdate.IsEnabled = !_partsBusy && _watchedRows.Any(r => r.IsSelected == true);
        btnCheckUpdate.Classes.Set("primary", _watchedRows.Any(r => r.IsSelected == true && HasNews(r.Remarks)));
    }

    private void ShowMore(bool show)
    {
        cardMore.IsVisible = show;
        txtMore.Text = show ? L.UpdLess : L.UpdMore;
        iconMore.RenderTransform = show ? new RotateTransform(180) : null;
    }

    private void RefreshApp()
    {
        var state = _updater.State;
        var latest = _updater.LatestVersion;
        txtAppVersion.Text = string.Format(L.UpdAppTitle, V2pnInfo.DisplayVersion);
        spinApp.IsVisible = state is EV2pnUpdateState.Checking or EV2pnUpdateState.Downloading;
        txtAppState.Text = state switch
        {
            EV2pnUpdateState.Checking => L.UpdChecking,
            EV2pnUpdateState.UpToDate => V2pnInfo.IsLocalVersion(V2pnInfo.Version) ? L.UpdLocalUpToDate : L.UpdUpToDate,
            EV2pnUpdateState.Available => string.Format(L.UpdAvailable, latest),
            EV2pnUpdateState.Downloading => string.Format(L.UpdDownloading, latest)
                + (_updater.Progress.IsNullOrEmpty() ? string.Empty : $"  {_updater.Progress}"),
            EV2pnUpdateState.Ready => string.Format(L.UpdReady, latest),
            EV2pnUpdateState.Failed when _updater.Error == ResUI.MsgV2pnUpdatePreflight ||
                _updater.Error == string.Format(ResUI.MsgV2pnUpdateConnectionFailed, latest) => _updater.Error,
            EV2pnUpdateState.Failed => _updater.InstallFailed ? string.Format(L.UpdInstallFailed, latest)
                : _updater.DownloadFailed ? string.Format(L.UpdDownloadFailed, latest) : L.UpdFailed,
            _ => L.UpdIdle,
        };
        ToolTip.SetTip(txtAppState, state == EV2pnUpdateState.Failed ? _updater.Error : null);
        txtAppState.Classes.Set("warn", state == EV2pnUpdateState.Failed);

        btnAppAction.Content = state switch
        {
            EV2pnUpdateState.Available when _updater.ByWinGet => L.UpdThroughWinGet,
            EV2pnUpdateState.Available or EV2pnUpdateState.Downloading => L.UpdInstall,
            EV2pnUpdateState.Ready => L.UpdRestart,
            EV2pnUpdateState.Failed => L.UpdRetry,
            EV2pnUpdateState.UpToDate => L.UpdCheckAgain,
            _ => L.UpdCheckNow,
        };
        btnAppAction.IsEnabled = state is not (EV2pnUpdateState.Checking or EV2pnUpdateState.Downloading);
        // The solid button is for news; checking again stays quiet.
        btnAppAction.Classes.Set("primary", state is EV2pnUpdateState.Available or EV2pnUpdateState.Ready);
        btnWhatsNew.IsVisible = state is EV2pnUpdateState.Available or EV2pnUpdateState.Downloading or EV2pnUpdateState.Ready;
    }

    private async Task OnAppActionAsync()
    {
        switch (_updater.State)
        {
            case EV2pnUpdateState.Ready:
                await _updater.InstallAsync();
                break;

            case EV2pnUpdateState.Available when _updater.ByWinGet:
                if (V2pnWorkGuard.WarnIfActive()) return;
                if (DesktopDialog.MainWindow is MainWindow main && V2pnWinGet.StartUpgrade())
                {
                    await main.RequestQuitAsync();
                }
                break;

            case EV2pnUpdateState.Available:
                if (V2pnWorkGuard.WarnIfActive()) return;
                // The person asked for it, so it installs as soon as it is downloaded and checked.
                await _updater.CheckAsync(download: true);
                if (_updater.State == EV2pnUpdateState.Ready)
                {
                    await _updater.InstallAsync();
                }
                break;

            default:
                // Asking again is also how a person retries a version whose install was rolled back.
                await _updater.CheckAsync(download: AppUpdates.Auto(_config), retryFailed: true);
                break;
        }
    }

    /// <summary>"commit abc1234", or with uncommitted changes when the build had them.</summary>
    private static string? BuiltFrom() => V2pnInfo.Commit is not { Length: > 0 } commit ? null
        : commit.EndsWith('+') ? string.Format(L.UpdBuiltFromChanged, commit.TrimEnd('+')) : string.Format(L.UpdBuiltFrom, commit);

    private void RefreshDev()
    {
        // A build under way or one that failed is news; the folded settings open to show it.
        if (_dev.State is EV2pnDevBuildState.Building or EV2pnDevBuildState.Installing or EV2pnDevBuildState.Failed && !cardMore.IsVisible)
        {
            ShowMore(true);
        }
        var on = togDevMode.IsChecked == true;
        panelDevBody.IsVisible = on;
        if (!on)
        {
            return;
        }

        // A build from the developer mode knows where it came from; that folder is the natural default.
        if (_config.UiItem.V2pnDevSource.IsNullOrEmpty() && V2pnDevBuild.IsSourceFolder(V2pnInfo.SourceDir))
        {
            _config.UiItem.V2pnDevSource = V2pnInfo.SourceDir;
            _ = ConfigTextHandler.SaveConfig();
        }
        var source = _config.UiItem.V2pnDevSource;
        var sourceOk = V2pnDevBuild.IsSourceFolder(source);
        txtDevSource.Text = source.IsNullOrEmpty() ? L.DevSourceNone : sourceOk ? source : $"{source}: {L.DevSourceBad}";
        txtDevSource.Classes.Set("warn", !source.IsNullOrEmpty() && !sourceOk);

        var state = _dev.State;
        var busy = state is EV2pnDevBuildState.Building or EV2pnDevBuildState.Installing;
        // A build that was installed and rolled back leaves its version behind until the next build.
        var rolledBack = state == EV2pnDevBuildState.Idle && V2pnDevBuild.FailedVersion() is { } failed && failed != V2pnInfo.Version ? failed : null;
        spinDev.IsVisible = busy;
        txtDevState.Text = state switch
        {
            EV2pnDevBuildState.Building => _dev.Step.IsNullOrEmpty() ? L.DevBuilding : string.Format(L.DevBuildingStep, _dev.Step),
            EV2pnDevBuildState.Installing => L.DevInstalling,
            EV2pnDevBuildState.Failed => string.Format(L.DevFailed, _dev.Error),
            _ when _backError != null => _backError,
            _ when rolledBack != null => string.Format(L.DevInstallFailed, rolledBack),
            _ => L.DevIdle,
        };
        txtDevState.Classes.Set("warn", state == EV2pnDevBuildState.Failed || (state == EV2pnDevBuildState.Idle && (_backError != null || rolledBack != null)));

        btnDevBuild.Content = state == EV2pnDevBuildState.Building ? L.DevCancel : L.DevBuild;
        btnDevBuild.IsEnabled = state == EV2pnDevBuildState.Building || (state != EV2pnDevBuildState.Installing && sourceOk);
        btnDevBuild.Classes.Set("primary", state != EV2pnDevBuildState.Building);
        btnDevLog.IsVisible = rolledBack != null ? File.Exists(V2pnDevBuild.InstallLogPath)
            : state is EV2pnDevBuildState.Building or EV2pnDevBuildState.Failed && File.Exists(V2pnDevBuild.LogPath);

        rowDevRelease.IsVisible = V2pnInfo.IsLocalVersion(V2pnInfo.Version);
        txtDevRelease.Text = string.Format(L.DevOnLocal, BuiltFrom() ?? V2pnInfo.Version);
        btnDevRelease.IsEnabled = !busy && _updater.State is not (EV2pnUpdateState.Checking or EV2pnUpdateState.Downloading);
    }

    private async Task ChooseSourceAsync()
    {
        // The picker belongs to the window this panel is in, so it opens over it.
        var storage = TopLevel.GetTopLevel(this)?.StorageProvider;
        string? folder = null;
        try
        {
            if (storage != null)
            {
                var picked = await storage.OpenFolderPickerAsync(new Avalonia.Platform.Storage.FolderPickerOpenOptions
                {
                    Title = L.DevSource,
                    AllowMultiple = false,
                    SuggestedStartLocation = await storage.TryGetFolderFromPathAsync(new Uri(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))),
                });
                if (picked.Count > 0)
                {
                    folder = Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath(picked[0]);
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("V2pn developer mode: folder picker", ex);
        }
        if (folder.IsNullOrEmpty())
        {
            return;
        }
        _config.UiItem.V2pnDevSource = folder;
        await ConfigTextHandler.SaveConfig();
        RefreshDev();
    }

    private async Task OnDevBuildAsync()
    {
        if (_dev.State == EV2pnDevBuildState.Building)
        {
            _dev.Cancel();
            return;
        }
        if (V2pnWorkGuard.WarnIfActive()) return;
        _backError = null;
        // The build goes on, and installs, after this window is closed.
        await _dev.BuildAndInstallAsync(_config.UiItem.V2pnDevSource ?? string.Empty);
    }

    private void OpenDevLog()
    {
        var log = V2pnDevBuild.FailedVersion() != null && _dev.State == EV2pnDevBuildState.Idle ? V2pnDevBuild.InstallLogPath : V2pnDevBuild.LogPath;
        if (File.Exists(log))
        {
            ProcUtils.ProcessStart(log);
        }
    }

    private async Task OnBackToReleaseAsync()
    {
        if (V2pnWorkGuard.WarnIfActive()) return;
        _backError = null;
        btnDevRelease.IsEnabled = false;
        if (!await _updater.ReturnToReleaseAsync())
        {
            _backError = string.Format(L.DevBackFailed, _updater.Error ?? L.UpdFailed);
        }
        RefreshDev();
    }
}

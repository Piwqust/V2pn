using System.Collections.Concurrent;
using ServiceLib.Services;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.ViewModels;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    private CancellationTokenSource? _replacementSearch;
    private AvailabilityCheckResult? _replacementCheck;
    private AvailabilityCheckResult? _offerOtherCountriesFor;

    // The subscription of the selected server, for what its provider reports next to Connect.
    private string? _activeSubId;

    // VPN rights were asked for and refused; cleared by the next attempt or by disconnecting.
    private bool _tunDenied;
    private Func<Task>? _fixPrimary;
    private Func<Task>? _fixSecondary;

    private void SetTunDenied(bool denied)
    {
        if (denied)
        {
            V2pnCoreWatch.ClearFailure();
        }
        if (_tunDenied != denied)
        {
            _tunDenied = denied;
            RefreshStatePill();
        }
    }

    /// <summary>
    /// An action next to the problem, only for causes V2pn has seen itself: a taken port opens the port setting,
    /// refused VPN rights can be asked for again or traded for proxy mode. An unknown failure keeps its own words
    /// and points at the log instead of guessing.
    /// </summary>
    private void RefreshFixActions(bool faulted, bool enabled)
    {
        string? text = null;
        (string Label, Func<Task> Run)? primary = null;
        (string Label, Func<Task> Run)? secondary = null;
        var showLog = (L.FixShowLog, (Func<Task>)(() =>
        {
            ShowPage(L.MenuLog, MsgPage);
            return Task.CompletedTask;
        }));
        if (faulted && V2pnCoreWatch.FailureCause == EV2pnFailureCause.PortBusy)
        {
            text = V2pnCoreWatch.FailureDetail;
            primary = V2pnCoreWatch.OwnPortBusy
                ? (L.Connect, async () => { await V2pnConnectionService.Instance.ConnectAsync(); })
                : (L.FixChangePort, () => ViewModel?.OpenLocalPortSettingAsync() ?? Task.CompletedTask);
            secondary = showLog;
        }
        else if (faulted && V2pnCoreWatch.CoreError is { } coreError)
        {
            text = L.CoreErrorText(coreError);
            if (coreError.Kind == EV2pnCoreErrorKind.RuleList)
            {
                primary = (L.FixDownloadLists, DownloadListsAndConnectAsync);
                secondary = showLog;
            }
            else if (!coreError.IsAboutTheServer)
            {
                primary = showLog;
            }
            else if (_activeSubId.IsNotEmpty())
            {
                var subId = _activeSubId!;
                primary = (L.SubUpdateNow, () => UpdateSubWithStateAsync(subId, viaVpn: false));
                secondary = (L.FixOtherServer, SwitchFromFailedServerAsync);
            }
            else
            {
                primary = (L.FixOtherServer, SwitchFromFailedServerAsync);
                secondary = showLog;
            }
        }
        else if (faulted)
        {
            text = V2pnCoreWatch.FailureDetail.IsNotEmpty()
                ? $"{Shorten(V2pnCoreWatch.FailureDetail!, 160)} {L.UnknownFailureExplain}"
                : L.UnknownFailureExplain;
            primary = showLog;
        }
        else if (_tunDenied)
        {
            text = L.TunDeniedExplain;
            primary = (L.FixTryVpnAgain, () =>
            {
                if (enabled)
                {
                    lstMode.SelectedIndex = 1;
                }
                else
                {
                    ToggleConnection(true);
                }
                return Task.CompletedTask;
            });
            if (!enabled)
            {
                secondary = (L.FixUseProxy, () =>
                {
                    SetTunDenied(false);
                    lstMode.SelectedIndex = 0;
                    ToggleConnection(true);
                    return Task.CompletedTask;
                });
            }
        }

        else if (SubscriptionOver(_activeSubId) is { } over)
        {
            text = over.Text;
            var subId = _activeSubId!;
            primary = (L.SubUpdateNow, () => UpdateSubWithStateAsync(subId, viaVpn: false));
            if (over.Page.IsNotEmpty())
            {
                secondary = (L.SubWebPage, () =>
                {
                    ExternalLink.Open(over.Page);
                    return Task.CompletedTask;
                });
            }
        }

        // Something went wrong on screen: the report for support is one click away.
        btnDiagnostics.IsVisible = faulted || _tunDenied
            || ViewModel?.StatusBarViewModel.CurrentAvailability.IsFailure == true;
        RefreshBypassUi(ViewModel?.StatusBarViewModel.CurrentAvailability.IsFailure == true);

        txtProblem.Text = text;
        txtProblem.IsVisible = text.IsNotEmpty();
        _fixPrimary = primary?.Run;
        _fixSecondary = secondary?.Run;
        btnFixPrimary.Content = primary?.Label;
        btnFixPrimary.IsVisible = primary != null;
        btnFixSecondary.Content = secondary?.Label;
        btnFixSecondary.IsVisible = secondary != null;
    }

    /// <summary>
    /// The core turned the route down for a list its files lack: the files were replaced by others, or the source was
    /// changed. Gets the lists the route in use needs and connects.
    /// </summary>
    private async Task DownloadListsAndConnectAsync()
    {
        var vm = ViewModel;
        if (_routeBusy || vm == null)
        {
            return;
        }
        _routeBusy = true;
        var done = false;
        try
        {
            btnFixPrimary.IsEnabled = false;
            ShowToast(ToastKind.Info, L.ListsDownloading);
            var route = vm.StatusBarViewModel.SelectedRouting;
            var russian = RoutingPresets.KindOf(route?.Id) is { } kind
                ? kind != RoutingPresetKind.All
                : route?.RuleSet?.Contains("geosite:ru-", StringComparison.OrdinalIgnoreCase) == true;
            done = await vm.DownloadRuleListsAsync(russian);
        }
        finally
        {
            _routeBusy = false;
            btnFixPrimary.IsEnabled = true;
        }
        if (!done)
        {
            ShowToast(ToastKind.Error, L.ListsDownloadFailed);
            return;
        }
        await V2pnConnectionService.Instance.ConnectAsync();
    }

    /// <summary>The provider's own word that the subscription is over: expired, or out of traffic.</summary>
    private (string Text, string? Page)? SubscriptionOver(string? subId)
    {
        if (SubInfoManager.Instance.Get(subId) is not { HasUserInfo: true } info)
        {
            return null;
        }
        var sub = ViewModel?.ProfilesViewModel.SubNavItems.FirstOrDefault(s => s.Id == subId)?.Item;
        var name = SideSubRow.NameOf(sub);
        var page = info.WebPageUrl.IsNotEmpty() ? info.WebPageUrl : info.SupportUrl;
        if (info.Expire > 0 && info.Expire < DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        {
            var date = DateTimeOffset.FromUnixTimeSeconds(info.Expire).LocalDateTime.ToString("d MMMM yyyy", CultureInfo.CurrentUICulture);
            return (string.Format(L.SubExpiredNotice, name, date), page);
        }
        if (info.Total > 0 && info.Upload + info.Download >= info.Total)
        {
            return (string.Format(L.SubTrafficOutNotice, name), page);
        }
        return null;
    }

    private Task ShowDiagnosticsAsync() => ShowDiagnosticsTabAsync(false);

    internal async Task ShowDiagnosticsTabAsync(bool ip)
    {
        try
        {
            var status = ViewModel?.StatusBarViewModel;
            var routeId = status?.SelectedRouting?.Id;
            var route = RoutingPresets.KindOf(routeId) is { } kind ? RoutingPresets.Id(kind) : routeId.IsNullOrEmpty() ? "none" : "custom";
            var snapshot = await V2pnDiagnostics.CollectAsync(_config, status?.CurrentAvailability, status?.AvailabilityCheckedAt, route);
            await ShowPopup(new DiagnosticsView(V2pnDiagnostics.Format(snapshot), CreateIpInfoView, ip));
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(ShowDiagnosticsAsync), ex);
        }
    }

    private static async Task RunFixAsync(Func<Task>? fix)
    {
        if (fix == null)
        {
            return;
        }
        try
        {
            await fix();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(RunFixAsync), ex);
        }
    }

    private void RefreshReplacementAction(AvailabilityCheckResult check, bool enabled)
    {
        if (_replacementSearch != null && !ReferenceEquals(check, _replacementCheck))
        {
            _replacementSearch.Cancel();
        }
        var searching = _replacementSearch is { IsCancellationRequested: false };
        // The always-connected mode is looking already; a second search beside it would only hold it back.
        btnReplacement.IsVisible = enabled && check.CanSearchForReplacement && !V2pnAlwaysOn.On(_config);
        var label = searching ? L.CancelServerSearch
            : ReferenceEquals(_offerOtherCountriesFor, check) ? L.CheckOtherCountries : L.FindWorkingServer;
        txtReplacement.Text = label;
        Avalonia.Automation.AutomationProperties.SetName(btnReplacement, label);
    }

    private async Task FindWorkingServerAsync()
    {
        if (_replacementSearch is { } running)
        {
            running.Cancel();
            btnReplacement.IsEnabled = false;
            return;
        }

        var status = ViewModel?.StatusBarViewModel;
        var profiles = ViewModel?.ProfilesViewModel;
        var origin = status?.CurrentAvailability;
        if (origin?.CanSearchForReplacement != true || profiles == null)
        {
            return;
        }

        using var search = new CancellationTokenSource();
        _replacementSearch = search;
        _replacementCheck = origin;
        RefreshReplacementAction(origin, enabled: true);
        var indexId = _config.IndexId;
        bool IsCurrent() => !search.IsCancellationRequested && _config.IndexId == indexId
            && ReferenceEquals(status!.CurrentAvailability, origin);

        try
        {
            var current = await ConfigDbQuery.GetProfileItem(indexId);
            if (current == null || !IsCurrent())
            {
                return;
            }

            var country = ServerCountry(current);
            var otherCountries = ReferenceEquals(_offerOtherCountriesFor, origin);
            var places = await ReplacementsFor(current);
            var best = await ProbeReplacementAsync(otherCountries ? places.OtherCountries : places.SameCountry, search.Token);
            // Nothing in this subscription: the person asked, so another one may answer, named in the question below.
            var fromElsewhere = false;
            if (best == null && !otherCountries && IsCurrent())
            {
                best = await ProbeReplacementAsync(places.SameCountryElsewhere, search.Token);
                fromElsewhere = best != null;
            }
            if (!IsCurrent())
            {
                return;
            }
            if (best == null)
            {
                if (!otherCountries && places.OtherCountries.Count > 0)
                {
                    _offerOtherCountriesFor = origin;
                    ShowToast(ToastKind.Warning, L.NoServersInCountryResponded);
                }
                else
                {
                    ShowToast(ToastKind.Warning, L.NoneResponding);
                }
                return;
            }

            var place = CountryName(ServerCountry(best));
            var confirm = otherCountries
                ? string.Format(L.ConfirmReplacementOtherCountry, CountryName(country), CountryResolver.ServerName(best), place)
                : fromElsewhere
                    ? string.Format(L.ConfirmReplacementOtherSource, CountryResolver.ServerName(best), place, await SourceNameAsync(best))
                    : string.Format(L.ConfirmReplacement, CountryResolver.ServerName(best), place);
            if (await UI.ShowYesNo(confirm, L.SwitchServer, icon: "SemiIconRefresh") == ButtonResult.Yes && IsCurrent())
            {
                await profiles.SetDefaultServer(best.IndexId);
            }
            else if (fromElsewhere && IsCurrent() && places.OtherCountries.Count > 0)
            {
                // Not that one: the other countries of this subscription come next.
                _offerOtherCountriesFor = origin;
            }
        }
        catch (OperationCanceledException) when (search.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(FindWorkingServerAsync), ex);
            if (IsCurrent())
            {
                ShowToast(ToastKind.Warning, L.CheckFailureHint);
            }
        }
        finally
        {
            _replacementSearch = null;
            _replacementCheck = null;
            btnReplacement.IsEnabled = true;
            RefreshStatePill();
        }
    }

    private bool _searchingOtherServer;

    /// <summary>
    /// "Try another server" after a server whose settings the core refused: nothing is connected to check against, so
    /// this searches on its own, nearest choice first, and asks before it switches and connects.
    /// </summary>
    private async Task SwitchFromFailedServerAsync()
    {
        var profiles = ViewModel?.ProfilesViewModel;
        var failed = _config.IndexId;
        if (_searchingOtherServer || profiles == null)
        {
            return;
        }
        _searchingOtherServer = true;
        try
        {
            if (await ConfigDbQuery.GetProfileItem(failed) is not { } current)
            {
                return;
            }
            ShowToast(ToastKind.Info, L.OtherServerSearching);
            using var search = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            var places = await ReplacementsFor(current);
            var best = await ProbeReplacementAsync(places.SameCountry, search.Token);
            var otherCountry = false;
            if (best == null)
            {
                best = await ProbeReplacementAsync(places.OtherCountries, search.Token);
                otherCountry = best != null;
            }
            var otherSource = false;
            if (best == null)
            {
                best = await ProbeReplacementAsync(places.SameCountryElsewhere, search.Token);
                otherSource = best != null;
            }
            if (_config.IndexId != failed)
            {
                return;
            }
            if (best == null)
            {
                ShowToast(ToastKind.Warning, L.NoneResponding);
                return;
            }
            var place = CountryName(ServerCountry(best));
            var confirm = otherSource
                ? string.Format(L.ConfirmReplacementOtherSource, CountryResolver.ServerName(best), place, await SourceNameAsync(best))
                : otherCountry
                    ? string.Format(L.ConfirmReplacementOtherCountry, CountryName(ServerCountry(current)), CountryResolver.ServerName(best), place)
                    : string.Format(L.ConfirmReplacement, CountryResolver.ServerName(best), place);
            if (await UI.ShowYesNo(confirm, L.SwitchServer, icon: "SemiIconRefresh") == ButtonResult.Yes && _config.IndexId == failed)
            {
                await profiles.SetDefaultServer(best.IndexId);
                await V2pnConnectionService.Instance.ConnectAsync();
            }
        }
        catch (OperationCanceledException)
        {
            ShowToast(ToastKind.Warning, L.NoneResponding);
        }
        finally
        {
            _searchingOtherServer = false;
        }
    }

    private async Task<ProfileItem?> ProbeReplacementAsync(List<ProfileItem> candidates, CancellationToken cancellationToken)
    {
        if (candidates.Count == 0)
        {
            return null;
        }

        var delays = new ConcurrentDictionary<string, int>();
        var service = new SpeedtestService(_config, result =>
        {
            if (result.IndexId.IsNotEmpty() && int.TryParse(result.Delay, out var delay) && delay > 0)
            {
                delays[result.IndexId] = delay;
            }
            return Task.CompletedTask;
        });
        await Task.Run(() => service.RunLoop(ESpeedActionType.Realping, candidates, cancellationToken), cancellationToken);
        return candidates.Where(p => delays.ContainsKey(p.IndexId)).MinBy(p => delays[p.IndexId]);
    }

    /// <summary>Where another server for <paramref name="current"/> may come from (V2pnServerPicker.Replacements).</summary>
    private static async Task<V2pnReplacements> ReplacementsFor(ProfileItem current) =>
        V2pnServerPicker.Replacements(current, await ConfigDbQuery.ProfileItems(string.Empty) ?? [], ServerCountry,
            p => V2pnPartnerLive.Instance.Hidden(p.Subid, p.Remarks, p.Address));

    /// <summary>Where a server comes from, as the question about switching to it names it.</summary>
    private static async Task<string> SourceNameAsync(ProfileItem server) =>
        server.Subid.IsNullOrEmpty()
            ? L.SourceOwnServers
            : string.Format(L.SourceSubscription, SideSubRow.NameOf(await ConfigDbQuery.GetSubItem(server.Subid)));

    #region Switching by itself (V2pnAutoSwitch)

    private readonly V2pnAutoSwitch _autoSwitch = new();
    private DispatcherTimer? _recheckTimer;
    private bool _autoSwitching;
    private int _consecutiveFailures;

    /// <summary>Checks a working connection again every few minutes, quietly, so a server that dies is noticed.</summary>
    private void StartConnectionRecheck()
    {
        if (_recheckTimer != null)
        {
            return;
        }
        _recheckTimer = new DispatcherTimer { Interval = V2pnAutoSwitch.Recheck };
        _recheckTimer.Tick += async (_, _) =>
        {
            if (!_autoSwitching && ViewModel?.StatusBarViewModel is { } status &&
                V2pnConnectionService.Instance.IsConnected && V2pnAutoSwitch.CanRecheck(status.CurrentAvailability))
            {
                await status.TestServerAvailability(quiet: true);
            }
        };
        _recheckTimer.Start();
    }

    /// <summary>After every check: check a failure once more, then switch to a working server of the same country.</summary>
    private async Task OnCheckForAutoSwitchAsync()
    {
        if (ViewModel?.StatusBarViewModel is not { } status || _autoSwitching)
        {
            return;
        }
        var check = status.CurrentAvailability;
        if (check.State != AvailabilityState.Checking)
        {
            _consecutiveFailures = check.IsFailure ? Math.Min(4, _consecutiveFailures + 1) : 0;
            if (_recheckTimer is { IsEnabled: true } timer)
            {
                timer.Stop();
                timer.Interval = V2pnAutoSwitch.NextCheck(_consecutiveFailures);
                timer.Start();
            }
        }
        if (check.State is AvailabilityState.Unchecked or AvailabilityState.Checking or AvailabilityState.Unsupported)
        {
            return;
        }
        var server = _config.IndexId;
        var action = _autoSwitch.OnResult(V2pnAutoSwitch.MayAct(_config, CommandWaiting), V2pnConnectionService.Instance.IsConnected, server, check, DateTime.UtcNow);
        if (action == EV2pnAutoAction.RecheckSoon)
        {
            await Task.Delay(V2pnAutoSwitch.Confirm);
            if (_config.IndexId == server && V2pnConnectionService.Instance.IsConnected
                && ReferenceEquals(status.CurrentAvailability, check) && !_autoSwitching)
            {
                await status.TestServerAvailability();
            }
        }
        else if (action == EV2pnAutoAction.Search && _replacementSearch == null)
        {
            await AutoSwitchAsync(server, check);
        }
    }

    private async Task AutoSwitchAsync(string? server, AvailabilityCheckResult origin)
    {
        var status = ViewModel?.StatusBarViewModel;
        var profiles = ViewModel?.ProfilesViewModel;
        if (_autoSwitching || status == null || profiles == null)
        {
            return;
        }
        _autoSwitching = true;
        try
        {
            if (await ConfigDbQuery.GetProfileItem(server) is not { } current)
            {
                return;
            }
            using var search = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            // By itself V2pn stays in the server's own subscription: another one is another operator.
            var best = await ProbeReplacementAsync((await ReplacementsFor(current)).SameCountry, search.Token);
            _autoSwitch.Searched(DateTime.UtcNow);
            // The person may have changed the server, disconnected or got the old one back meanwhile, or a command
            // may be waiting for its confirmation now.
            if (best == null || _config.IndexId != server || !V2pnConnectionService.Instance.IsConnected || CommandWaiting)
            {
                return;
            }
            // The failure that started this search is minutes old by now, and a reload since then (the network came
            // back, a way was tried) cleared the state, which reads as "not available" as well. Look once more
            // before giving the server up: only a failure seen now is a reason to leave it.
            var latest = await status.TestServerAvailability() ?? status.CurrentAvailability;
            if (_config.IndexId != server || !V2pnConnectionService.Instance.IsConnected || CommandWaiting)
            {
                return;
            }
            if (!V2pnAutoSwitch.StillFailing(latest))
            {
                Logging.SaveLog($"V2pn: {CountryResolver.ServerName(current)} is not failing now ({latest.State}); staying on it");
                _autoSwitch.Recovered();
                return;
            }
            Logging.SaveLog($"V2pn: {CountryResolver.ServerName(current)} ({current.IndexId}) stopped answering ({latest.State}); switched to {CountryResolver.ServerName(best)} ({best.IndexId}) in the same country");
            await profiles.SetDefaultServer(best.IndexId);
            if (_config.IndexId == best.IndexId)
            {
                V2pnHistory.Note("auto-switch");
            }
            ShowToast(ToastKind.Info, string.Format(L.AutoSwitched, CountryResolver.ServerName(current), CountryResolver.ServerName(best)));
        }
        catch (OperationCanceledException)
        {
            // The search took too long; the button stays for the person.
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(AutoSwitchAsync), ex);
        }
        finally
        {
            _autoSwitching = false;
        }
    }

    #endregion Switching by itself (V2pnAutoSwitch)

    private static string CountryName(string? code) =>
        WorldMap.Instance.Get(code)?.Name ?? (code.IsNotEmpty() ? code! : L.UnknownServerCountry);

    private static string? ServerCountry(ProfileItem profile) =>
        V2pnPartnerLive.Instance.Describe(profile.Subid, profile.Remarks, profile.Address)?.Country
        ?? CountryResolver.Resolve(profile.Remarks);
}

using Avalonia.Automation;
using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Views.EditionLooks;

namespace v2rayN.Desktop.Views;

// A provider's own tab (partner.json "tab", Editions/TabScene.cs) in the window: what it shows comes from V2pn's own
// state and from the provider's subscription, and what its buttons do is done here, with V2pn's own ways of doing it.
// The header is covered while the tab is up, so V2pn's true state stands in the title bar.
public partial class MainWindow : ITabActions
{
    // The provider's servers with what their names say; the ping and the choice are laid over them every second.
    private List<(ProfileItemModel Model, TabServer Shown)> _tabServers = [];
    private List<SubItem> _tabSubs = [];
    private string? _tabServersOf;

    // The last provider's tab, kept while V2pn's own is open.
    private (string Key, string Of, TabScene Scene)? _tabKept;
    private bool _tabStaleServers = true;
    private readonly HashSet<string> _tabMeasured = new(StringComparer.Ordinal);
    private DateTime _tabServersAt;

    private bool _tabOnline = true;
    private DateTime _tabOnlineAt;
    private bool _tabPushing;
    private bool _tabChecking;
    private CancellationTokenSource? _tabPicking;

    // The server last used of each provider, for its Connect while the connection is elsewhere.
    private readonly Dictionary<string, string> _tabLastServer = new(StringComparer.Ordinal);

    // The payment pages opened, by provider; kept while the person looks at another tab.
    private readonly Dictionary<string, (string SubId, V2pnPaymentWatch Watch)> _tabPayments = new(StringComparer.Ordinal);
    private bool _tabPeeking;

    private static readonly Lazy<MapPlace?> _tabHome = new(() => MapCities.OfTimeZone(TimeZoneInfo.Local.Id));

    private Border? _titlePill;
    private TextBlock? _titlePillText;

    private void InitTab()
    {
        (_titlePill, _titlePillText) = TitlePill();
        // Ahead of the update badge, in the same place of the title bar.
        if (btnNewUpdate.Parent is StackPanel row)
        {
            row.Children.Insert(0, _titlePill);
        }
        SubInfoManager.Instance.Changed += subId =>
        {
            _tabStaleServers = true;
            NoteTabUsage(subId);
        };
        Activated += (_, _) =>
        {
            // Back from the payment page, perhaps.
            foreach (var (_, watch) in _tabPayments.Values)
            {
                watch.Soon();
            }
        };
    }

    private static (Border Pill, TextBlock Text) TitlePill()
    {
        var text = new TextBlock();
        var pill = new Border
        {
            Classes = { "state" },
            Margin = new Thickness(10, 0, 0, 0),
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7, Children = { new Avalonia.Controls.Shapes.Ellipse { Classes = { "statedot" } }, text } },
        };
        return (pill, text);
    }

    /// <summary>A provider's own tab is what the window shows.</summary>
    private bool TabCovers => _scene is TabScene && editionHost.IsVisible;

    /// <summary>V2pn's own word on the connection, in the title bar while a provider's tab covers the header that has it.</summary>
    private void RefreshTitlePill()
    {
        if (_titlePill == null || _titlePillText == null)
        {
            return;
        }
        var verdict = AutomationProperties.GetName(txtStatePill) ?? string.Empty;
        _titlePill.IsVisible = TabCovers && verdict.Length > 0;
        if (!_titlePill.IsVisible)
        {
            return;
        }
        foreach (var c in new[] { "safe", "unsafe", "warn", "checking" })
        {
            _titlePill.Classes.Set(c, pillState.Classes.Contains(c));
        }
        var place = CurrentState() != ProtectionState.Unprotected && _hasServer ? txtHeaderTitle.Text : null;
        var text = place.IsNullOrEmpty() ? verdict : $"{verdict} · {place}";
        // The mini window has room for the dot.
        _titlePillText.IsVisible = _tier != BodyTier.Stacked;
        _titlePillText.Text = text;
        _titlePill.Padding = _tier == BodyTier.Stacked ? new Thickness(7) : new Thickness(12, 5);
        ToolTip.SetTip(_titlePill, ToolTip.GetTip(pillState) as string ?? text);
        AutomationProperties.SetName(_titlePill, text);
    }

    /// <summary>A tab that fails to build leaves V2pn's own layout in place, not a broken window.</summary>
    private TabScene? BuildTab(V2pnPartner partner, V2pnTab tab)
    {
        var key = $"{partner.Id}|{partner.Folder}|{tab.Key}|{CultureInfo.CurrentUICulture.Name}";
        if (_tabKept is { } kept && kept.Key == key)
        {
            // Back from V2pn's own tab: the same screens, at once and where they were left.
            kept.Scene.Again();
            return kept.Scene;
        }
        try
        {
            var page = _tabKept is { } before && before.Of == partner.Id ? before.Scene.Page : null;
            var scene = new TabScene(partner, tab, this, this) { Relit = FollowScene };
            if (page != null)
            {
                scene.Open(page);
            }
            _tabStaleServers = true;
            _tabKept = (key, partner.Id, scene);
            return scene;
        }
        catch (Exception ex)
        {
            Logging.SaveLog($"V2pn tab of {partner.Id}", ex);
            return null;
        }
    }

    private async Task PushTabAsync(TabScene scene)
    {
        if (_tabPushing || Editions.Look is not { Pack.Tab: { } tab } partner)
        {
            return;
        }
        _tabPushing = true;
        try
        {
            await ReadTabServersAsync(partner);
            await ReadOnlineAsync();
            WatchPayment(partner);
            if (ReferenceEquals(_scene, scene))
            {
                scene.Update(await TabNowAsync(partner, tab));
                RefreshTitlePill();
            }
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_scene, scene))
            {
                DropScene(ex);
            }
        }
        finally
        {
            _tabPushing = false;
        }
    }

    /// <summary>The tab is deleted: installed again, it starts from its first screen and reads everything anew.</summary>
    private void ForgetTab(string partnerId)
    {
        _tabPicking?.Cancel();
        if (_tabKept?.Of == partnerId)
        {
            _tabKept = null;
        }
        if (_tabServersOf == partnerId)
        {
            (_tabServersOf, _tabServers, _tabSubs) = (null, [], []);
        }
        _tabLastServer.Remove(partnerId);
        _tabPayments.Remove(partnerId);
        _tabStaleServers = true;
    }

    /// <summary>The tab at once, not at the next tick: after something the person did.</summary>
    private void PushTabNow()
    {
        if (_scene is TabScene tab)
        {
            _ = PushTabAsync(tab);
        }
    }

    // ---- what it shows ----

    /// <summary>The provider's subscriptions and servers, read again after a change and once a minute.</summary>
    private async Task ReadTabServersAsync(V2pnPartner partner)
    {
        if (_tabServersOf == partner.Id && !_tabStaleServers && DateTime.UtcNow - _tabServersAt < TimeSpan.FromMinutes(1))
        {
            return;
        }
        (_tabStaleServers, _tabServersAt) = (false, DateTime.UtcNow);
        var subs = (await ConfigDbQuery.SubItems() ?? []).Where(s => V2pnPartners.Instance.ForSubscription(s)?.Id == partner.Id).ToList();
        var ids = subs.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var models = ids.Count == 0 ? [] : (await ConfigDbQuery.ProfileModels(string.Empty, string.Empty) ?? [])
            .Where(m => m.Subid != null && ids.Contains(m.Subid) && !V2pnPartnerLive.Instance.Hidden(m.Subid, m.Remarks, m.Address)).ToList();
        _tabSubs = subs;
        _tabServers = TabServerList.Named(models, m => V2pnPartnerLive.Instance.Describe(partner, m.Remarks, m.Address));
        _tabServersOf = partner.Id;
        if (IsVisible && subs.Count > 0)
        {
            // The plan's name and the load of the servers, as often as V2pn asks any provider.
            _ = RefreshPartnerApiAsync(partner, subs);
        }
    }

    // Reading the adapters takes milliseconds, so it is done aside and not every second.
    private async Task ReadOnlineAsync()
    {
        if (DateTime.UtcNow - _tabOnlineAt < TimeSpan.FromSeconds(_tabOnline ? 5 : 2))
        {
            return;
        }
        _tabOnlineAt = DateTime.UtcNow;
        _tabOnline = await Task.Run(V2pnNetworkReady.Now);
    }

    private async Task<List<TabServer>> TabServersNowAsync(V2pnPartner partner)
    {
        var tests = (await ProfileExManager.Instance.GetProfileExs()).GroupBy(t => t.IndexId).ToDictionary(g => g.Key, g => g.First());
        var servers = _tabServers.Select(s =>
        {
            var test = tests.GetValueOrDefault(s.Shown.IndexId);
            return s.Shown with { Delay = test?.Delay ?? 0, Favorite = test?.IsFavorite == true };
        }).ToList();
        // The server in use; while that is not this provider's, the one its Connect would take: the last used, else the quickest.
        var chosen = servers.FirstOrDefault(s => s.IndexId == _config.IndexId);
        if (chosen != null)
        {
            _tabLastServer[partner.Id] = chosen.IndexId;
        }
        chosen ??= servers.FirstOrDefault(s => s.IndexId == _tabLastServer.GetValueOrDefault(partner.Id))
            ?? servers.Where(s => s.Delay > 0).MinBy(s => s.Delay) ?? servers.FirstOrDefault();
        return servers.Select(s => s.IndexId == chosen?.IndexId ? s with { Selected = true } : s).ToList();
    }

    /// <summary>
    /// Measures the servers nobody has measured yet, once each while V2pn runs and a few dozen at a time: a list that says
    /// "not measured" everywhere does not help to choose.
    /// </summary>
    private void MeasureTabServers(List<TabServer> servers)
    {
        if (!_seen || !_tabOnline || ViewModel?.ProfilesViewModel is not { IsPingTesting: false } profiles)
        {
            return;
        }
        var fresh = servers.Where(s => s.Delay == 0 && !_tabMeasured.Contains(s.IndexId)).Take(40).Select(s => s.IndexId).ToHashSet(StringComparer.Ordinal);
        if (fresh.Count == 0)
        {
            return;
        }
        _tabMeasured.UnionWith(fresh);
        _ = profiles.PingProfilesAsync(_tabServers.Select(s => s.Model).Where(m => fresh.Contains(m.IndexId)).ToList());
    }

    private bool TabServerInUse => _tabServers.Any(s => s.Shown.IndexId == _config.IndexId);

    private SubInfoItem? TabInfo(string? indexId)
    {
        var subId = _tabServers.FirstOrDefault(s => s.Shown.IndexId == indexId).Model?.Subid;
        return SubInfoManager.Instance.Get(subId) ?? _tabSubs.Select(s => SubInfoManager.Instance.Get(s.Id)).FirstOrDefault(i => i != null);
    }

    private async Task<TabSnapshot> TabNowAsync(V2pnPartner partner, V2pnTab tab)
    {
        var now = DateTimeOffset.Now;
        var servers = await TabServersNowAsync(partner);
        var server = servers.FirstOrDefault(s => s.Selected);
        if (server != null && _mapExitIndexId == server.IndexId && _mapExit is { Latitude: { } exitLat, Longitude: { } exitLon })
        {
            // "My IP", asked through this very server, says where it really is.
            server = server with { Place = new MapPlace(exitLat, exitLon, server.City, _mapExit.CountryCode?.ToUpperInvariant()) };
        }
        var info = TabInfo(server?.IndexId);
        var (_, verdict) = V2pnConnectionVerdict.Of(Snapshot());
        var on = CurrentState() != ProtectionState.Unprotected;
        var mine = TabServerInUse;
        var check = ViewModel?.StatusBarViewModel.CurrentAvailability;
        // Only what V2pn's own header would call wrong, and only about this provider's server.
        var problem = mine && (_tunDenied
            || verdict is EV2pnVerdict.KillSwitch or EV2pnVerdict.CoreStopped or EV2pnVerdict.CoreFailed
            || (verdict == EV2pnVerdict.CheckProblem && check?.IsFailure == true));
        var asked = info is { LastAttemptTime: > 0 };
        var sub = _tabSubs.Count == 0 ? V2pnTabSub.Guest : V2pnTabRules.SubOf(info, now);
        if (sub == V2pnTabSub.Ok && servers.Count == 0 && asked)
        {
            sub = V2pnTabSub.Paused;
        }
        // Not while a connection comes up: its own check goes first.
        if (sub == V2pnTabSub.Ok && verdict is not (EV2pnVerdict.Connecting or EV2pnVerdict.Reconnecting or EV2pnVerdict.Checking
            or EV2pnVerdict.Searching or EV2pnVerdict.NoInternet))
        {
            MeasureTabServers(servers);
        }
        var watch = _tabPayments.GetValueOrDefault(partner.Id).Watch;
        var live = _statusView?.Live ?? default;
        var status = ViewModel?.StatusBarViewModel;
        var options = new HashSet<TabOption>();
        void Option(TabOption option, bool isOn)
        {
            if (isOn)
            {
                options.Add(option);
            }
        }
        Option(TabOption.Vpn, lstMode.SelectedItem == itemModeVpn);
        Option(TabOption.RussiaDirect, RoutingPresets.KindOf(status?.SelectedRouting?.Id) == RoutingPresetKind.RussiaDirect);
        Option(TabOption.ChangeFailed, V2pnAutoSwitch.Enabled(_config));
        Option(TabOption.StartWithSystem, _config.GuiItem.AutoRun);
        return new TabSnapshot
        {
            State = new V2pnTabState
            {
                Sub = sub,
                Online = _tabOnline,
                Connected = on && mine,
                Problem = problem,
                Payment = watch?.State ?? V2pnTabPayment.None,
                Days = V2pnTabRules.DaysOf(info, now),
                Left = V2pnTabRules.LeftOf(info),
                HasPay = PayLink(tab, info) != null,
                HasCabinet = CabinetLink(partner, tab, info) != null,
                HasSupport = SupportLink(partner, tab, info) != null,
                Stale = info is { LastResult: EV2pnSubUpdateResult.Unreachable, FailedInRow: >= 2, LastGoodTime: > 0 },
                NeedsNewer = tab.NeedsNewer,
                Elsewhere = on && !mine && _tabSubs.Count > 0,
                LocalOnly = mine && verdict == EV2pnVerdict.LocalOnly,
            },
            Phase = _tabPicking != null ? TabPhase.Wait
                : !on || !mine ? TabPhase.Off
                : verdict is EV2pnVerdict.Connecting or EV2pnVerdict.Reconnecting or EV2pnVerdict.Checking or EV2pnVerdict.Searching
                    or EV2pnVerdict.NoInternet ? TabPhase.Wait : TabPhase.On,
            Verdict = AutomationProperties.GetName(txtStatePill),
            ProblemTitle = AutomationProperties.GetName(txtStatePill),
            ProblemText = txtProblem.IsVisible && txtProblem.Text.IsNotEmpty() ? txtProblem.Text : ToolTip.GetTip(pillState) as string,
            ProblemFix = btnFixPrimary.IsVisible ? btnFixPrimary.Content as string : btnReplacement.IsVisible ? txtReplacement.Text : btnRetryConnection.IsVisible ? L.TabCheckAgain : null,
            Server = server,
            Servers = TabServerList.Fold(servers),
            // From the person's own "My IP" lookup; before one, the city of the computer's time zone, without its name.
            Home = _mapDirect is { Latitude: { } lat, Longitude: { } lon }
                ? new MapPlace(lat, lon, _mapDirect.City ?? _mapDirect.Country, _mapDirect.CountryCode?.ToUpperInvariant())
                : _tabHome.Value,
            ExitIp = mine && check?.Ip.IsNotEmpty() == true ? check.Ip : null,
            HomeIp = NonEmpty(_mapDirect?.Ip),
            Down = live.Down,
            Up = live.Up,
            Since = live.Since,
            Info = info,
            Plan = _apiPartner == partner.Id ? NonEmpty(_partnerAccount?.Plan) : null,
            Announce = (_apiPartner == partner.Id ? NonEmpty(_partnerAccount?.Note) : null) ?? NonEmpty(info?.Announce),
            Usage = tab.Has(V2pnTabKinds.Usage) ? V2pnTabUsage.Instance.For(info?.Id, DateOnly.FromDateTime(DateTime.Today)) : [],
            On = options,
            Checking = _tabChecking,
        };
    }

    /// <summary>Keeps count of what is spent a day, for the providers whose tab shows it, whichever tab is open.</summary>
    private static void NoteTabUsage(string subId)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                var asking = Editions.Tabs.Where(p => p.Pack.Tab?.Has(V2pnTabKinds.Usage) == true).ToList();
                if (asking.Count == 0 || await ConfigDbQuery.GetSubItem(subId) is not { } item)
                {
                    return;
                }
                if (asking.Any(p => V2pnPartnerTrust.DomainAllowed(p.Listing, item.Url) || V2pnPartners.Instance.DebugPartnerOf(subId) == p.Id))
                {
                    V2pnTabUsage.Instance.Note(SubInfoManager.Instance.Get(subId), DateOnly.FromDateTime(DateTime.Today));
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog("V2pn tab usage", ex);
            }
        });
    }

    // The panel's links are the person's own and come first; then the tab's; then the pack's.
    private static string? PayLink(V2pnTab tab, SubInfoItem? info) => NonEmpty(info?.ExpiryButtonUrl) ?? tab.Links.Pay;

    private static string? CabinetLink(V2pnPartner partner, V2pnTab tab, SubInfoItem? info) =>
        NonEmpty(info?.WebPageUrl) ?? tab.Links.Cabinet ?? NonEmpty(partner.Pack.CabinetUrl);

    private static string? SupportLink(V2pnPartner partner, V2pnTab tab, SubInfoItem? info) =>
        NonEmpty(info?.SupportUrl) ?? tab.Links.Support ?? NonEmpty(partner.Pack.SupportUrl);

    // ---- waiting for a payment ----

    private void WatchPayment(V2pnPartner partner)
    {
        if (!_tabPayments.TryGetValue(partner.Id, out var payment))
        {
            return;
        }
        var before = payment.Watch.State;
        var after = payment.Watch.Look(SubInfoManager.Instance.Get(payment.SubId), DateTimeOffset.UtcNow);
        if (after == V2pnTabPayment.Arrived && before != after)
        {
            Logging.SaveLog($"V2pn: the payment to {partner.Id} is in");
            // The term is here; the servers that came back with it are fetched now, once.
            _ = UpdateSubWithStateAsync(payment.SubId, viaVpn: false);
        }
        else if (payment.Watch.Due(DateTimeOffset.UtcNow) && !_tabPeeking)
        {
            _ = PeekAsync(payment.SubId);
        }
    }

    private async Task PeekAsync(string subId)
    {
        _tabPeeking = true;
        try
        {
            await Task.Run(() => new SubscriptionHandler(_config, false, (_, _) => Task.CompletedTask).PeekAsync(subId));
        }
        finally
        {
            _tabPeeking = false;
        }
    }

    /// <summary>
    /// Opens the payment page and starts to wait. A page that does not answer from here (payment sites are often blocked
    /// together with the VPN's) gives way to the provider's spare one, when it named one.
    /// </summary>
    private async Task OpenPaymentAsync(V2pnPartner partner, V2pnTab tab, SubInfoItem? info)
    {
        var page = PayLink(tab, info);
        if (page == null)
        {
            OpenPartnerLink(partner, CabinetLink(partner, tab, info));
            return;
        }
        // A tg:// link opens Telegram: there is no page to ask.
        if (tab.Links.Reserve is { } reserve && page.StartsWith("http", StringComparison.OrdinalIgnoreCase) && !await Task.Run(() => AnswersAsync(page)))
        {
            Logging.SaveLog($"V2pn: the payment page of {partner.Id} does not answer; its spare one is opened");
            page = reserve;
        }
        OpenPartnerLink(partner, page);
        if (_tabSubs.FirstOrDefault(s => s.Id == info?.Id)?.Id is { } subId)
        {
            var watch = _tabPayments.TryGetValue(partner.Id, out var known) && known.SubId == subId ? known.Watch : new V2pnPaymentWatch();
            watch.Opened(info, DateTimeOffset.UtcNow);
            _tabPayments[partner.Id] = (subId, watch);
        }
    }

    /// <summary>Whether a site answers at all, with whatever status. Asked the way the browser would: through the system's proxy.</summary>
    private static async Task<bool> AnswersAsync(string url)
    {
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            using var answer = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or NotSupportedException or UriFormatException)
        {
            return false;
        }
    }

    // ---- what its buttons do ----

    void ITabActions.Do(V2pnTabDo what) => _ = RunInTabAsync(what.ToString(), (partner, tab) => DoInTabAsync(what, partner, tab));

    /// <summary>One thing at a time for the open tab's provider; a failure is logged and never takes the window down.</summary>
    private async Task RunInTabAsync(string name, Func<V2pnPartner, V2pnTab, Task> run)
    {
        if (Editions.Look is not { Pack.Tab: { } tab } partner)
        {
            return;
        }
        try
        {
            await run(partner, tab);
        }
        catch (Exception ex)
        {
            Logging.SaveLog($"V2pn tab of {partner.Id}: {name}", ex);
        }
        PushTabNow();
    }

    private async Task DoInTabAsync(V2pnTabDo what, V2pnPartner partner, V2pnTab tab)
    {
        var server = (await TabServersNowAsync(partner)).FirstOrDefault(s => s.Selected);
        var info = TabInfo(server?.IndexId);
        var payment = _tabPayments.GetValueOrDefault(partner.Id).Watch;
        switch (what)
        {
            case V2pnTabDo.Connect:
                _tabPicking?.Cancel();
                if (payment?.State == V2pnTabPayment.Arrived)
                {
                    payment.Stop();
                }
                if (server == null)
                {
                    ShowToast(ToastKind.Warning, string.Format(L.ActionNoServers, partner.Name));
                    return;
                }
                await ConnectToAsync(server.IndexId);
                break;

            case V2pnTabDo.Pay:
            case V2pnTabDo.ReopenPayment:
                await OpenPaymentAsync(partner, tab, info);
                break;

            case V2pnTabDo.StopWaiting:
            case V2pnTabDo.Hide:
                payment?.Stop();
                break;

            case V2pnTabDo.Cabinet:
                OpenPartnerLink(partner, CabinetLink(partner, tab, info));
                break;

            case V2pnTabDo.Support:
                await CopyForSupportAsync(info);
                OpenPartnerLink(partner, SupportLink(partner, tab, info));
                break;

            case V2pnTabDo.Check:
                await CheckTabAsync();
                break;

            case V2pnTabDo.SignIn:
                (_scene as TabScene)?.AskSignIn();
                break;

            case V2pnTabDo.UpdateApp:
                MenuCheckUpdate_Click(null, new RoutedEventArgs());
                break;

            case V2pnTabDo.AppFix:
                if (btnFixPrimary.IsVisible)
                {
                    await RunFixAsync(_fixPrimary);
                }
                else if (btnReplacement.IsVisible)
                {
                    await FindWorkingServerAsync();
                }
                else if (ViewModel is { } vm)
                {
                    await vm.StatusBarViewModel.TestServerAvailability();
                }
                break;
        }
    }

    /// <summary>The network and the provider's panel, asked again now.</summary>
    private async Task CheckTabAsync()
    {
        if (_tabChecking)
        {
            return;
        }
        _tabChecking = true;
        PushTabNow();
        try
        {
            _tabOnlineAt = default;
            await ReadOnlineAsync();
            if (!_tabOnline)
            {
                return;
            }
            foreach (var sub in _tabSubs.ToList())
            {
                await UpdateSubWithStateAsync(sub.Id, viaVpn: false);
            }
            _tabStaleServers = true;
        }
        finally
        {
            _tabChecking = false;
        }
    }

    /// <summary>What the provider's support asks first: V2pn's version, the system, the state and the last error. No address, no link.</summary>
    private async Task CopyForSupportAsync(SubInfoItem? info)
    {
        var state = AutomationProperties.GetName(txtStatePill) ?? string.Empty;
        var lines = new List<string> { string.Format(L.TabSupportLine, V2pnInfo.Version, System.Runtime.InteropServices.RuntimeInformation.OSDescription.Trim(), state) };
        if (txtProblem.IsVisible && txtProblem.Text.IsNotEmpty())
        {
            lines.Add(txtProblem.Text!);
        }
        if (info is { LastResult: not EV2pnSubUpdateResult.Ok, LastAttemptTime: > 0 })
        {
            var detail = SubscriptionHandler.SafeDetail(info.LastResultDetail);
            lines.Add($"{L.TabDiagSub}: {info.LastResult}{(detail == null ? string.Empty : $", {detail}")}");
        }
        await AvaUtils.SetClipboardData(this, string.Join(Environment.NewLine, lines));
        ShowToast(ToastKind.Info, L.TabCopiedForSupport);
    }

    void ITabActions.Stop()
    {
        if (_tabPicking != null)
        {
            _tabPicking.Cancel();
            return;
        }
        ToggleConnection(false);
        PushTabNow();
    }

    void ITabActions.Connect(string indexId)
    {
        // A server chosen by hand is the choice, not the one a test still running would find.
        _tabPicking?.Cancel();
        _ = RunInTabAsync("connect", (_, _) => ConnectToAsync(indexId));
    }

    /// <summary>
    /// Whether the person has done nothing about the connection since: a test of servers takes seconds, and what it finds
    /// must not turn the VPN on after they turned it off, or leave the server they chose meanwhile.
    /// </summary>
    private Func<bool> Untouched()
    {
        var (asked, server) = (V2pnConnectionService.Instance.Requests, _config.IndexId);
        return () => asked == V2pnConnectionService.Instance.Requests && server == _config.IndexId && !_quitStarted;
    }

    void ITabActions.ConnectBest() => _ = RunInTabAsync("best", (partner, _) => ConnectFastestAsync(partner, _ => true));

    void ITabActions.ConnectIn(string place) => _ = RunInTabAsync("connect in", (partner, _) => ConnectFastestAsync(partner,
        s => string.Equals(s.Code, place, StringComparison.OrdinalIgnoreCase) || s.Purposes.Contains(place)));

    /// <summary>Tests the provider's servers that <paramref name="wanted"/> names and connects to the quickest that answers.</summary>
    private async Task ConnectFastestAsync(V2pnPartner partner, Func<TabServer, bool> wanted)
    {
        if (_tabPicking != null)
        {
            return;
        }
        var ids = _tabServers.Where(s => wanted(s.Shown)).Select(s => s.Shown.IndexId).ToHashSet(StringComparer.Ordinal);
        if (ids.Count == 0)
        {
            ShowToast(ToastKind.Warning, string.Format(L.TabNoneThere, partner.Name));
            return;
        }
        using var picking = new CancellationTokenSource();
        var untouched = Untouched();
        _tabPicking = picking;
        PushTabNow();
        string? best = null;
        try
        {
            var (all, models) = await PartnerServersAsync(partner);
            // With one server there is nothing to choose from.
            best = ids.Count == 1 ? ids.First()
                : V2pnPartnerChoice.Fastest(await MeasureAsync(partner, all.Where(c => ids.Contains(c.Id)).ToList(), models).WaitAsync(picking.Token))?.Server.Id;
        }
        catch (OperationCanceledException) when (picking.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            _tabPicking = null;
        }
        if (best == null)
        {
            ShowToast(ToastKind.Warning, string.Format(L.ActionNoAnswer, partner.Name));
            return;
        }
        if (untouched())
        {
            await ConnectToAsync(best);
        }
    }

    async Task ITabActions.RaceAsync(IReadOnlyList<string> indexIds, Action<string, int> answered, Action<string> won)
    {
        await RunInTabAsync("race", async (partner, _) =>
        {
            if (_tabPicking != null || ViewModel?.ProfilesViewModel is not { } profiles)
            {
                return;
            }
            var ids = indexIds.ToHashSet(StringComparer.Ordinal);
            using var picking = new CancellationTokenSource();
            var untouched = Untouched();
            _tabPicking = picking;
            PushTabNow();
            void Heard(string id, int delay)
            {
                if (ids.Contains(id))
                {
                    answered(id, delay);
                }
            }
            profiles.Pinged += Heard;
            string? best = null;
            try
            {
                var (all, models) = await PartnerServersAsync(partner);
                best = V2pnPartnerChoice.Fastest(await MeasureAsync(partner, all.Where(c => ids.Contains(c.Id)).ToList(), models).WaitAsync(picking.Token))?.Server.Id;
                if (best != null && untouched())
                {
                    // A moment to see who it was.
                    won(best);
                    await Task.Delay(900, picking.Token);
                }
            }
            catch (OperationCanceledException) when (picking.IsCancellationRequested)
            {
                return;
            }
            finally
            {
                profiles.Pinged -= Heard;
                _tabPicking = null;
            }
            if (best == null)
            {
                ShowToast(ToastKind.Warning, string.Format(L.ActionNoAnswer, partner.Name));
                return;
            }
            if (untouched())
            {
                await ConnectToAsync(best);
            }
        });
    }

    async Task<bool[,]?> ITabActions.QrAsync()
    {
        if (Editions.Look is not { Pack.Tab: not null } partner)
        {
            return null;
        }
        await ReadTabServersAsync(partner);
        // The subscription of the server in use, else the provider's first one.
        var mine = _tabServers.FirstOrDefault(s => s.Shown.IndexId == _config.IndexId).Model?.Subid;
        var sub = _tabSubs.FirstOrDefault(s => s.Id == mine) ?? _tabSubs.FirstOrDefault();
        // The code is the link: a provider that keeps its link from being passed on keeps it from here too.
        var locked = await V2pnLocks.Instance.ForSubAsync(sub?.Id);
        if (locked.Any)
        {
            NoticeManager.Instance.Enqueue(string.Format(ResUI.V2pnLockedSub, locked.PartnerName));
            return null;
        }
        var code = V2pnSubs.IsHttpLink(sub?.Url) ? await Task.Run(() => QRCodeUtils.Squares(sub.Url)) : null;
        if (code == null)
        {
            ShowToast(ToastKind.Warning, L.TabQrNone);
        }
        return code;
    }

    void ITabActions.Favorite(string indexId, bool on) => _ = RunInTabAsync("favorite", async (_, _) =>
    {
        if (ViewModel?.ProfilesViewModel is { } profiles && _tabServers.FirstOrDefault(s => s.Shown.IndexId == indexId).Model is { } model)
        {
            model.IsFavorite = !on;
            await profiles.ToggleFavoriteAsync(model);
        }
    });

    void ITabActions.Set(TabOption option, bool on) => _ = RunInTabAsync($"set {option}", async (_, _) =>
    {
        switch (option)
        {
            case TabOption.Vpn:
                lstMode.SelectedItem = on ? itemModeVpn : itemModeProxy;
                break;
            case TabOption.RussiaDirect:
                await SelectPresetAsync(on ? RoutingPresetKind.RussiaDirect : RoutingPresetKind.All);
                break;
            case TabOption.ChangeFailed:
                _config.UiItem.V2pnAutoSwitch = on;
                await ConfigTextHandler.SaveConfig();
                break;
            case TabOption.StartWithSystem:
                _config.GuiItem.AutoRun = on;
                if (!await AutoStartupHandler.UpdateTask(_config))
                {
                    _config.GuiItem.AutoRun = !on;
                }
                await ConfigTextHandler.SaveConfig();
                break;
        }
    });

    void ITabActions.Mail(string address) => _ = RunInTabAsync("mail", async (_, _) =>
    {
        // Whether the computer has a mail program nobody knows, so the address is copied too.
        await AvaUtils.SetClipboardData(this, address);
        ShowToast(ToastKind.Info, string.Format(L.TabMailCopied, address));
        ExternalLink.Mail(address);
    });

    void ITabActions.OpenChat() => _ = RunInTabAsync("chat", async (partner, tab) =>
    {
        var server = (await TabServersNowAsync(partner)).FirstOrDefault(s => s.Selected);
        OpenPartnerLink(partner, SupportLink(partner, tab, TabInfo(server?.IndexId)));
    });

    async Task<int?> ITabActions.DiagnoseAsync(Action<int> passed)
    {
        if (Editions.Look is not { Pack.Tab: not null } partner)
        {
            return null;
        }
        // 1. The computer's own network.
        if (!await Task.Run(V2pnNetworkReady.Now))
        {
            return 0;
        }
        passed(0);
        // 2. The subscription, asked again: a server of one that is over does not answer either, and that is not its fault.
        await CheckTabAsync();
        await ReadTabServersAsync(partner);
        var info = TabInfo(_config.IndexId);
        if (_tabServers.Count == 0 || V2pnTabRules.SubOf(info, DateTimeOffset.Now) != V2pnTabSub.Ok)
        {
            return 1;
        }
        passed(1);
        // 3. A few of the servers: a request through each, so it also says that sites open through them.
        var (all, models) = await PartnerServersAsync(partner);
        var ids = _tabServers.Select(s => s.Shown.IndexId).OrderByDescending(id => id == _config.IndexId).Take(8).ToHashSet(StringComparer.Ordinal);
        if (V2pnPartnerChoice.Fastest(await MeasureAsync(partner, all.Where(c => ids.Contains(c.Id)).ToList(), models)) == null)
        {
            return 2;
        }
        passed(2);
        // 4. Names of sites.
        if (!await Task.Run(NamesWorkAsync))
        {
            return 3;
        }
        passed(3);
        // 5. The connection itself, when it is on.
        if (CurrentState() != ProtectionState.Unprotected && ViewModel is { } vm)
        {
            var check = await vm.StatusBarViewModel.TestServerAvailability() ?? vm.StatusBarViewModel.CurrentAvailability;
            if (check.IsFailure)
            {
                return 4;
            }
        }
        passed(4);
        return null;
    }

    private static async Task<bool> NamesWorkAsync()
    {
        try
        {
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            return (await System.Net.Dns.GetHostAddressesAsync("example.com", limit.Token)).Length > 0;
        }
        catch (Exception ex) when (ex is System.Net.Sockets.SocketException or OperationCanceledException)
        {
            return false;
        }
    }

    bool ITabActions.OffersCode => Editions.Look is { } partner && V2pnPartnerLogin.Offers(partner);

    void ITabActions.SignInByCode() => OpenProviderLogin(Editions.Look?.Id);

    async Task<string?> ITabActions.SignInByLinkAsync(string url)
    {
        if (Editions.Look is not { } partner || ViewModel == null)
        {
            return L.LoginAddFailed;
        }
        // A link from elsewhere is an ordinary subscription: it belongs to V2pn's own tab, not to this provider.
        if (!V2pnSubs.IsHttpLink(url) || !V2pnPartnerTrust.DomainAllowed(partner.Listing, url))
        {
            return string.Format(L.TabLinkOther, partner.Name, partner.Listing.Domains.FirstOrDefault(d => d != "localhost") ?? partner.Name);
        }
        if (await V2pnSubs.AddSubscriptionAsync(_config, url) is not (var item, var existed))
        {
            return L.LoginAddFailed;
        }
        Logging.SaveLog($"V2pn: a link of {partner.Id} {(existed ? "found" : "added")} subscription {item.Id} in its tab");
        V2pnEdition.Instance.RecordSignIn(partner.Id);
        await ViewModel.ProfilesViewModel.RefreshSubscriptions();
        await UpdateAddedSubscriptionAsync(item.Id);
        _tabStaleServers = true;
        PushTabNow();
        return null;
    }
}

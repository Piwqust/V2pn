using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.ViewModels;

namespace v2rayN.Desktop.Views;

/// <summary>V2pn: "Всегда на связи" in the window (ServiceLib/V2pn/V2pnAlwaysOn*.cs): what it says and the page that turns it on.</summary>
public partial class MainWindow
{
    internal const int AlwaysOnTab = 6;

    private void InitAlwaysOn()
    {
        if (ViewModel is not { } vm)
        {
            return;
        }
        vm.CountryOf = ServerCountry;
        // Whoever chooses a server now goes first: a command that waits for its confirmation, or a search the person started.
        vm.ChoosingServer = () => CommandWaiting || _replacementSearch != null || _searchingOtherServer || _autoSwitching;
        V2pnAlwaysOn.StatusChanged.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => RefreshStatePill());
        V2pnAlwaysOn.Moved.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(move =>
            {
                var (to, country) = (CountryResolver.ServerName(move.To), CountryName(ServerCountry(move.To)));
                ShowToast(ToastKind.Info, move.Home ? L.AlwaysOnReturned(to, country)
                    : L.AlwaysOnMoved(move.From == null ? null : CountryResolver.ServerName(move.From), to, country, move.Down));
            });
        V2pnOwnRoutes.Moved.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(move =>
            {
                var (to, country) = (CountryResolver.ServerName(move.To), CountryName(ServerCountry(move.To)));
                ShowToast(ToastKind.Info, move.Home ? L.AlwaysOnRouteReturned(move.Name, to, country) : L.AlwaysOnRoute(move.Name, to, country));
            });
        _ = vm.StartAlwaysOnAsync();
    }

    /// <summary>What the state pill says while the mode brings the connection back.</summary>
    private static string AlwaysOnLabel(EV2pnVerdict verdict) => (verdict, V2pnAlwaysOn.Status) switch
    {
        (EV2pnVerdict.NoInternet, _) => L.StateNoInternet,
        (_, { Phase: EV2pnAlwaysOnPhase.Switching, Server: { } server }) => L.StateSwitching(Shorten(CountryResolver.ServerName(server), 40)),
        (_, { Phase: EV2pnAlwaysOnPhase.Waiting }) => L.StateWaiting,
        _ => L.StateSearching,
    };

    private static string AlwaysOnTip(EV2pnVerdict verdict) => verdict == EV2pnVerdict.NoInternet ? L.StateNoInternetTip
        : V2pnAlwaysOn.Status is { Total: > 0 } status ? L.StateSearchingTip(status.Tried, status.Total) : L.StateSearching;

    private sealed partial class ActivityPanel
    {
        private readonly StackPanel _ready = new() { Spacing = 8 };
        private readonly StackPanel _away = new() { Spacing = 8 };

        private void AlwaysOnPage()
        {
            var config = _config;
            var item = V2pnAlwaysOn.Item(config);
            Heading(L.AlwaysOn);
            _page.Children.Add(Label(L.AlwaysOnLead));

            _page.Children.Add(Row(Act(item.Enabled ? L.AlwaysOnTurnOff : L.AlwaysOnTurnOn, () => _ = TurnAsync(!item.Enabled), !item.Enabled)));
            if (item.Enabled)
            {
                var status = V2pnAlwaysOn.Status;
                _page.Children.Add(Label(!V2pnAlwaysOn.Keeping(config) ? L.AlwaysOnNotConnected
                    : status.Recovering ? AlwaysOnLabel(status.Phase == EV2pnAlwaysOnPhase.NoInternet ? EV2pnVerdict.NoInternet : EV2pnVerdict.Searching)
                    : L.AlwaysOnSince(DateTimeOffset.FromUnixTimeSeconds(item.Since).LocalDateTime, item.Switches, item.DownSeconds)));
                if (item is { ReturnHome: true, HomeCountry.Length: > 0, StandInId.Length: > 0 }
                    && !string.Equals(_host._mapCode, item.HomeCountry, StringComparison.OrdinalIgnoreCase))
                {
                    _page.Children.Add(Label(L.AlwaysOnAway(CountryName(item.HomeCountry)), true));
                }
                _away.Children.Clear();
                _page.Children.Add(_away);
                _ = FillRoutesAsync();
            }

            // What can go wrong on this very computer comes before how the mode works.
            Heading(L.AlwaysOnReady);
            _ready.Children.Clear();
            _page.Children.Add(_ready);
            _ = FillReadinessAsync();

            var options = new StackPanel();
            if (V2pnKeepAwake.Supported)
            {
                options.Children.Add(Option(L.AlwaysOnAwake, L.AlwaysOnAwakeHint, item.KeepAwake, on => item.KeepAwake = on));
            }
            options.Children.Add(Option(L.AlwaysOnReturn, L.AlwaysOnReturnHint, item.ReturnHome, on => item.ReturnHome = on));
            _page.Children.Add(options);

            Heading(L.AlwaysOnHow);
            foreach (var line in L.AlwaysOnDoes)
            {
                _page.Children.Add(Dotted(line, null));
            }
        }

        private async Task TurnAsync(bool on)
        {
            try
            {
                if (_host.ViewModel is { } vm)
                {
                    await vm.SetAlwaysOnAsync(on);
                }
                _host.RefreshStatePill();
                Select(AlwaysOnTab);
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(TurnAsync), ex);
                ShowError(ResUI.OperationFailed);
            }
        }

        /// <summary>The programs and sites that go through a stand-in now.</summary>
        private async Task FillRoutesAsync()
        {
            try
            {
                var routing = await ConfigDbHandler.GetDefaultRouting();
                foreach (var route in (await V2pnOwnRoutes.AllAsync(_config, routing?.RuleSet, ServerCountry)).Where(r => r.StandIn))
                {
                    if (await ConfigDbQuery.GetProfileItem(route.ServerId!) is { } server)
                    {
                        _away.Children.Add(Label(L.AlwaysOnRoute(route.Name, CountryResolver.ServerName(server), CountryName(ServerCountry(server))), true));
                    }
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(FillRoutesAsync), ex);
            }
        }

        private async Task FillReadinessAsync()
        {
            try
            {
                await SubInfoManager.Instance.LoadAsync();
                var servers = (await ConfigDbQuery.ProfileItems(string.Empty) ?? [])
                    .Where(p => !V2pnPartnerLive.Instance.Hidden(p.Subid, p.Remarks, p.Address)).ToList();
                var members = new Dictionary<string, List<ProfileItem>>();
                foreach (var group in servers.Where(s => s.ConfigType.IsGroupType()))
                {
                    members[group.IndexId] = await V2pnOwnRoutes.MembersAsync(group);
                }
                var found = V2pnAlwaysOnReadiness.Look(_config, servers, ServerCountry, await ConfigDbQuery.SubItems() ?? [],
                    SubInfoManager.Instance.Get, SideSubRow.NameOf, DateTimeOffset.UtcNow, V2pnAlwaysOnReadiness.SignsInByItself(),
                    group => members.GetValueOrDefault(group.IndexId) ?? []);
                _ready.Children.Clear();
                foreach (var one in found)
                {
                    _ready.Children.Add(Dotted(L.AlwaysOnReadiness(one), one.Good ? "V2Safe" : "V2PingMid"));
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(FillReadinessAsync), ex);
            }
        }

        /// <summary>A line with a dot before it: muted for a plain list, coloured by what it means for a check.</summary>
        private static Grid Dotted(string text, string? brush)
        {
            var dot = new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 6, Height = 6, Margin = new Thickness(1, 7, 0, 0), VerticalAlignment = VerticalAlignment.Top,
            };
            dot.Bind(Avalonia.Controls.Shapes.Shape.FillProperty, dot.GetResourceObservable(brush ?? "V2Faint"));
            var label = Label(text, brush == null);
            var row = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 10, Children = { dot, label } };
            Grid.SetColumn(label, 1);
            return row;
        }

        private Border Option(string title, string hint, bool on, Action<bool> set)
        {
            var text = new StackPanel
            {
                Classes = { "srowtext" },
                Children = { new TextBlock { Text = title, Classes = { "srowtitle" } }, new TextBlock { Text = hint, Classes = { "srowhint" } } },
            };
            var toggle = new ToggleSwitch { IsChecked = on, OnContent = null, OffContent = null, VerticalAlignment = VerticalAlignment.Center };
            Avalonia.Automation.AutomationProperties.SetName(toggle, title);
            toggle.IsCheckedChanged += (_, _) =>
            {
                set(toggle.IsChecked == true);
                _ = _host.ViewModel?.SaveAlwaysOnOptionsAsync();
                _ = FillReadinessAsync();
            };
            var grid = new Grid { ColumnDefinitions = new("*,Auto"), Children = { text, toggle } };
            Grid.SetColumn(toggle, 1);
            return new Border { Classes = { "srow" }, Child = grid };
        }
    }
}

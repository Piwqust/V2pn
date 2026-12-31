using Avalonia.Automation;
using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    private readonly V2pnLanRelay _lanRelay = new();
    private DispatcherTimer? _routeClock;
    private bool _routeMaintenanceBusy;
    private static long RouteNow => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    private readonly long _routeStartedAt = RouteNow;

    // Only the Xray generator replaces the routing table with the subscription's rules.
    private static bool ProviderOverridesSites(ProfileItem? profile) =>
        profile != null && profile.ConfigType != EConfigType.Custom &&
        AppManager.Instance.GetCoreType(profile, profile.ConfigType) != ECoreType.sing_box &&
        V2pnProviderRouting.For(profile) != null;

    private void StartRouteMaintenance()
    {
        if (_routeClock != null || OffscreenMode.IsOn ||
            Environment.GetEnvironmentVariable("V2PN_KEEP_SYSTEM_PROXY") == "1") return;
        _routeClock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _routeClock.Tick += async (_, _) => await MaintainRoutesAsync();
        _routeClock.Start();
        if (OperatingSystem.IsWindows()) _lanRelay.Start();
        Closed += (_, _) =>
        {
            _routeClock.Stop();
            _lanRelay.Dispose();
        };
        _ = MaintainRoutesAsync();
    }

    private async Task MaintainRoutesAsync()
    {
        if (_config?.UiItem == null) return;
        // The relay serializes its own checks. A slow adapter query must never block rule expiry.
        if (_config.UiItem.V2pnTrustedLan != null || _lanRelay.Address != null)
            _ = _lanRelay.RefreshAsync(_config);
        if (_routeMaintenanceBusy) return;
        _routeMaintenanceBusy = true;
        try
        {
            if (V2pnRoutePlan.Expire(_config.UiItem, RouteNow, out var expired))
            {
                var provider = false;
                var server = _config.IndexId;
                try
                {
                    await ConfigTextHandler.SaveConfig();
                    if (expired.Any(t => !t.Program && t.Until > _routeStartedAt) && server.IsNotEmpty() &&
                        !V2pnConnection.IsOff(_config))
                        provider = ProviderOverridesSites(await ConfigDbQuery.GetProfileItem(server));
                }
                finally
                {
                    // Even a failed write must not leave the live core using an expired direct exception.
                    // Legacy TUN can also run the same site rule in a separate sing-box process.
                    if (ViewModel?.StatusBarViewModel is { } status && IsConnected(status) &&
                        RoutingPresets.IsPreset(status.SelectedRouting?.Id) &&
                        V2pnRoutePlan.NeedsReload(expired, _routeStartedAt, status.EnableTun,
                            provider && server == _config.IndexId && !(status.EnableTun && _config.TunModeItem.EnableLegacyProtect)))
                        status.ReloadRequested.Publish();
                }
            }
        }
        catch (Exception ex) { Logging.SaveLog(nameof(MaintainRoutesAsync), ex); }
        finally { _routeMaintenanceBusy = false; }
    }

    internal async Task OpenRoutesHubAsync(int tab = 0)
    {
        btnRoute.Flyout?.Hide();
        if (ViewModel == null) return;
        var panel = new RoutesHub(this, tab);
        await ShowPopupAsync(panel);
        RefreshSiteRulesCount();
        RefreshAppRulesCount();
        if (panel.OpenSettings) await ViewModel.OpenLocalPortSettingAsync();
    }

    private sealed partial class RoutesHub : UserControl, IPopupView
    {
        private readonly MainWindow _host;
        private readonly StackPanel _page = new() { Spacing = 12 };
        private readonly TextBlock _message = Hint("");
        private readonly ScrollViewer _scroll = new() { MaxHeight = 510 };
        public bool ScrollsItself => true;
        private readonly List<Button> _tabs = [];
        private int _revision;
        private bool _busy;
        public bool OpenSettings { get; private set; }
        private string? Preset => _host.ViewModel?.StatusBarViewModel.SelectedRouting?.Id;
        private bool Tun => _host.ViewModel?.StatusBarViewModel is { } status &&
            (IsConnected(status) ? status.EnableTun : _config.UiItem.V2pnPreferTun);
        private static string T(string ru, string en) => CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? ru : en;
        public string PopupTitle => T("Маршруты и локальная сеть", "Routes and local network");

        public RoutesHub(MainWindow host, int tab)
        {
            _host = host;
            Width = 654;
            var navigation = Row();
            string[] labels = [T("Проверка", "Preview"), T("Сайты", "Sites"), T("Программы", "Apps"), T("Профили", "Profiles"), "LAN"];
            for (var i = 0; i < labels.Length; i++)
            {
                var index = i;
                var button = new Button { Content = labels[i] };
                Style(button);
                button.Click += (_, _) => { if (!_busy) Select(index); };
                navigation.Children.Add(button);
                _tabs.Add(button);
            }
            _message.IsVisible = false;
            _scroll.Content = _page;
            Content = PopupWindow.WithTabs(navigation, _scroll, _message, new Thickness(26,18,26,16));
            DetachedFromVisualTree += (_, _) => { _revision++; ClearQr(); };
            Select(Math.Clamp(tab, 0, labels.Length - 1));
        }

        private void Select(int tab)
        {
            _revision++;
            ClearQr();
            _page.Children.Clear();
            _scroll.Offset = default;
            _message.IsVisible = false;
            for (var i = 0; i < _tabs.Count; i++)
            {
                _tabs[i].Classes.Set("accent", i == tab);
                AutomationProperties.SetName(_tabs[i], _tabs[i].Content?.ToString() ?? "");
            }
            switch (tab)
            {
                case 0: Preview(); break;
                case 1:
                    if (!RoutingPresets.IsPreset(Preset)) _page.Children.Add(Hint(L.AppsOwnRules));
                    _page.Children.Add(new SiteRulesView(_config, () => _host.ApplyPresetRulesAsync(), embedded: true));
                    break;
                case 2:
                    Apps();
                    break;
                case 3: Profiles(); break;
                case 4: _ = LoadLanAsync(_revision); break;
            }
        }

        private static TextBlock Hint(string text) => new() { Text = text, Classes = { "srowhint" }, TextWrapping = TextWrapping.Wrap };
        private static TextBlock Title(string text) => new() { Text = text, FontSize = 17, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        private static TextBox Box(string label)
        {
            var box = new TextBox { PlaceholderText = label, MaxLength = 255 };
            AutomationProperties.SetName(box, label);
            return box;
        }
        private static WrapPanel Row(params Control[] items)
        {
            var row = new WrapPanel { Orientation = Orientation.Horizontal, ItemSpacing = 7, LineSpacing = 5 };
            foreach (var item in items) row.Children.Add(item);
            return row;
        }
        private static void Style(Button b) => b.Bind(ThemeProperty, b.GetResourceObservable("V2Button"));
        private Button ActionButton(string text, Func<Task> click, bool accent = false)
        {
            var b = new Button { Content = text };
            Style(b);
            if (accent) b.Classes.Add("accent");
            b.Click += async (_, _) =>
            {
                if (_busy) return;
                _busy = true;
                b.IsEnabled = false;
                _message.IsVisible = false;
                try { await click(); }
                catch (Exception ex)
                {
                    Logging.SaveLog(nameof(RoutesHub), ex);
                    Message(T("Не удалось выполнить действие. Проверьте журнал.", "Could not complete the action. Check the log."));
                }
                finally { b.IsEnabled = true; _busy = false; }
            };
            return b;
        }

        private void Message(string text)
        {
            _message.Text = text;
            _message.IsVisible = true;
        }

        private async Task<bool> ConfirmChangeAsync(string? extra = null)
        {
            if (_host.ViewModel?.StatusBarViewModel is not { } status || !IsConnected(status)) return true;
            var message = T("Для изменения правил V2pn переподключится. Активные соединения могут прерваться.",
                "Applying these rules reconnects V2pn. Active connections may be interrupted.");
            if (V2pnWorkGuard.Active) message = T("Включён режим непрерывной работы. ", "Work protection is active. ") + message;
            return await UI.ShowYesNo(message + extra, T("Применить", "Apply")) == ButtonResult.Yes;
        }

        private void Preview()
        {
            _page.Children.Add(Title(T("Куда пойдёт трафик?", "Where will the traffic go?")));
            _page.Children.Add(Hint(T("Предварительный разбор настроек без запроса к сайту. Введите домен или имя процесса. Для проверки приоритета укажите оба.",
                "Local rule preview. No request is sent. Enter a domain, an executable or both to see which takes priority.")));
            var domain = Box(T("Домен или ссылка", "Domain or URL"));
            var app = Box(T("Имя процесса, например ChatGPT.exe", "Process name, e.g. ChatGPT.exe"));
            var result = Hint("");
            result.IsVisible = false;
            domain.TextChanged += (_, _) => result.IsVisible = false;
            app.TextChanged += (_, _) => result.IsVisible = false;
            var processes = new ComboBox { IsVisible = false, MaxWidth = 570, HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(processes, T("Запущенные программы", "Running apps"));
            processes.SelectionChanged += (_, _) =>
            {
                if (processes.SelectedItem is string name) app.Text = name;
            };
            var pick = ActionButton(T("Выбрать программу", "Pick a running app"), async () =>
            {
                var programs = await Task.Run(V2pnRunningPrograms.Snapshot);
                processes.ItemsSource = programs.Select(p => p.Process).Distinct().Order().ToArray();
                processes.IsVisible = true;
                if (programs.Count != 0) processes.IsDropDownOpen = true;
            });
            var explain = ActionButton(T("Проверить", "Preview"), async () =>
            {
                var site = domain.Text;
                var program = app.Text;
                var value = await ExplainAsync(site, program);
                if (site != domain.Text || program != app.Text) return;
                result.Text = value;
                result.IsVisible = true;
            }, true);
            _page.Children.Add(domain);
            _page.Children.Add(app);
            _page.Children.Add(Row(explain, pick));
            _page.Children.Add(processes);
            _page.Children.Add(result);
            _page.Children.Add(new Border { Classes = { "hairline" } });
            _page.Children.Add(Title(T("Изменить правило", "Change a rule")));
            var target = new ComboBox { ItemsSource = new[] { T("Сайт и поддомены", "Site and subdomains"), T("Программа", "App") }, SelectedIndex = 0 };
            var duration = new ComboBox { ItemsSource = new[] { T("30 минут", "30 minutes"), T("1 час", "1 hour"), T("4 часа", "4 hours"), T("Постоянно", "Permanent") }, SelectedIndex = 0 };
            AutomationProperties.SetName(target, T("Цель правила", "Rule target"));
            AutomationProperties.SetName(duration, T("Срок действия", "Duration"));
            _page.Children.Add(Row(target, duration));
            _page.Children.Add(Hint(T("По истечении срока обычные правила вернутся даже в режиме непрерывной работы. Это может прервать соединения.",
                "Timed rules expire even with work protection on. Reapplying the normal rules may interrupt connections.")));
            async Task SetAsync(bool direct)
            {
                var program = target.SelectedIndex == 1;
                var value = (program ? app.Text : domain.Text) ?? "";
                int[] minutes = [30, 60, 240, 0];
                var lifetime = minutes[Math.Clamp(duration.SelectedIndex, 0, 3)];
                if (!RoutingPresets.IsPreset(Preset)) { Message(L.AppsOwnRules); return; }
                if (program && !Tun) { Message(L.AppsVpnOff); return; }
                if (program ? V2pnPresetRules.NormalizeProgram(value) == null : V2pnPresetRules.NormalizeDomain(value) == null)
                {
                    Message(program ? T("Укажите имя программы.", "Enter an app name.") : L.SitesNotADomain);
                    return;
                }
                var profile = _config.IndexId.IsNotEmpty() ? await ConfigDbQuery.GetProfileItem(_config.IndexId) : null;
                if (profile?.ConfigType == EConfigType.Custom && profile.PreSocksPort is not (> 0 and <= 65535))
                {
                    Message(T("Сервер использует собственную конфигурацию. Выберите сервер со стандартными правилами.",
                        "This server uses a custom configuration. Choose a server with standard routing."));
                    return;
                }
                if (!program && ProviderOverridesSites(profile))
                {
                    Message(T("Для этой подписки действуют правила провайдера. Сначала отключите их в настройках подписки.",
                        "Provider rules override site rules. Turn them off in subscription settings first."));
                    return;
                }
                if (!await ConfirmChangeAsync()) return;
                var ui = _config.UiItem;
                var before = V2pnRoutePlan.Snapshot(ui, Preset!, "");
                var timers = ui.V2pnTemporaryRoutes;
                V2pnBackups.Capture();
                if (!V2pnRoutePlan.Set(ui, value, program, direct, RouteNow, lifetime))
                {
                    Message(L.RuleLimit);
                    return;
                }
                await PersistRulesAsync(before, timers);
                Select(0);
                Message(T("Правило сохранено. Закрепления программ имеют приоритет.", "Rule saved. Server pins take priority."));
            }
            _page.Children.Add(Row(ActionButton(L.SitesProxy, () => SetAsync(false), true), ActionButton(L.SitesDirect, () => SetAsync(true))));
            foreach (var rule in V2pnRoutePlan.Active(_config.UiItem, RouteNow).OrderBy(t => t.Until))
            {
                var time = DateTimeOffset.FromUnixTimeSeconds(rule.Until).ToLocalTime().ToString("g");
                _page.Children.Add(Row(ActionButton(T("Завершить", "End now"), async () =>
                {
                    bool Finished()
                    {
                        if (rule.Until > RouteNow && _config.UiItem.V2pnTemporaryRoutes?.Contains(rule) == true) return false;
                        Select(0);
                        Message(T("Срок действия правила уже истёк.", "This rule has already expired."));
                        return true;
                    }
                    if (Finished() || !await ConfirmChangeAsync() || Finished()) return;
                    var timers = _config.UiItem.V2pnTemporaryRoutes;
                    _config.UiItem.V2pnTemporaryRoutes = (timers ?? []).Where(t => t != rule).ToList();
                    await PersistRulesAsync(V2pnRoutePlan.Snapshot(_config.UiItem, Preset ?? "", ""), timers);
                    Select(0);
                }), Hint($"{rule.Target} · {(rule.Direct ? L.SitesDirect : L.SitesProxy)} · {time}")));
            }
        }

        private async Task<string> ExplainAsync(string? site, string? process)
        {
            if (site.IsNullOrEmpty() && process.IsNullOrEmpty()) return T("Укажите сайт или программу.", "Enter a site or app.");
            if (site.IsNotEmpty() && V2pnPresetRules.NormalizeDomain(site) == null) return L.SitesNotADomain;
            if (process.IsNotEmpty() && V2pnPresetRules.NormalizeProgram(process) == null)
                return T("Неверное имя программы.", "Invalid app name.");
            var profile = _config.IndexId.IsNotEmpty() ? await ConfigDbQuery.GetProfileItem(_config.IndexId) : null;
            if (profile?.ConfigType == EConfigType.Custom)
                return T("У этого сервера собственная конфигурация. Её правила определяет ядро.", "The core uses a custom configuration for this server.");
            var pins = new List<V2pnPin>();
            var destinations = new Dictionary<string, string>();
            foreach (var pin in V2pnPins.All(_config).Where(V2pnPins.IsUsable))
            {
                if ((await V2pnOwnRoutes.StandInAsync(_config, pin) ?? await V2pnPins.FindServerAsync(pin)) is not { } target) continue;
                pins.Add(pin);
                destinations[pin.Id] = CountryResolver.ServerName(target);
            }
            var hint = V2pnRoutePlan.Explain(_config.UiItem, Preset, Tun, ProviderOverridesSites(profile),
                site, process, pins, RouteNow);
            var route = hint.Direct == true ? L.SitesDirect : L.SitesProxy;
            var server = profile == null ? "" : CountryResolver.ServerName(profile);
            if (hint.Direct == false && server.Length > 0) route += " · " + server;
            var text = hint.Source switch
            {
                EV2pnRouteSource.Pin => T("Закрепление", "Pinned route") + " · " + hint.Match + " → " +
                    destinations.GetValueOrDefault(hint.PinId ?? "", "—"),
                EV2pnRouteSource.Program => T("Правило программы", "App rule") + " · " + hint.Match + " → " + route,
                EV2pnRouteSource.Site => T("Правило сайта", "Site rule") + " · " + hint.Match + " → " + route,
                EV2pnRouteSource.TemporaryProgram or EV2pnRouteSource.TemporarySite => T("Временное правило", "Temporary rule") + " · " + hint.Match + " → " + route,
                EV2pnRouteSource.Provider => T("Действуют правила провайдера.", "Provider rules apply."),
                EV2pnRouteSource.Custom => T("Выбран собственный набор правил. См. редактор маршрутизации.", "A custom rule set is active. Check the routing editor."),
                _ => RoutingPresets.Title(RoutingPresets.KindOf(hint.Match)!.Value) +
                     (hint.Direct == false && server.Length > 0 ? " · " + server : "") +
                     T(". Точный путь зависит от геобаз, DNS, локальных адресов и правил блокировки.",
                         ". The actual path depends on geodata, DNS, private addresses and blocking rules.")
            };
            if (!Tun) text += T(" В режиме прокси программа должна сама использовать прокси. Правила процессов не действуют.",
                " In proxy mode applications must use the proxy. Process rules do not apply.");
            return text;
        }
    }
}

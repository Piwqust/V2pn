using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;
using v2rayN.Desktop.ViewModels;
using Process = System.Diagnostics.Process;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    internal static string Txt(string ru,string en) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? ru : en;
    private static string[] ActivityLabels => [Txt("Команды","Commands"), Txt("История","History"),
        Txt("Серверы","Servers"), Txt("Работа","Work"), Txt("Откат","Restore"), Txt("Ресурсы","Resources"),
        L.AlwaysOn];

    private void AddActivityItems()
    {
        menuHelp.Items.Add(new Separator());
        void Add(string title, Func<Task> open)
        {
            var item = new MenuItem { Header = title };
            item.Click += async (_,_) => await open();
            menuHelp.Items.Add(item);
        }
        Add(Txt("Поиск команд   Ctrl+K","Find commands   Ctrl+K"), () => OpenActivityAsync());
        Add(Txt("История соединения","Connection history"), () => OpenActivityAsync(1));
        Add(L.AlwaysOn, () => OpenActivityAsync(AlwaysOnTab));
        Add(Txt("Не прерывать работу","Work protection"), () => OpenActivityAsync(3));
        Add(Txt("Правила и профили","Rules and profiles"), () => OpenRoutesHubAsync());
        Add(Txt("Устройства в сети","LAN devices"), () => OpenRoutesHubAsync(4));
        Add(Txt("Версии и откат","Versions and restore"), () => OpenActivityAsync(4));
    }

    private static string UntilText() => V2pnWorkGuard.Until == DateTimeOffset.MaxValue
        ? Txt("До отключения режима","Until turned off")
        : Txt("До ","Until ") + V2pnWorkGuard.Until.LocalDateTime.ToString("HH:mm");
    private bool _wasProtected;
    private void StartActivity()
    {
        if (V2pnProfileArchive.TakeFailed(Utils.GetConfigPath()))
            Dispatcher.UIThread.Post(() => ShowToast(ToastKind.Error, Txt(
                "Профиль из копии не восстановлен: файлы были заняты. Работают прежние настройки и серверы.",
                "The profile was not restored: its files were in use. Your previous settings and servers are active.")));
        if (V2pnBackups.StartedWithDefaults)
            Dispatcher.UIThread.Post(() => ShowToast(ToastKind.Warning, Txt(
                "V2pn запущен с настройками по умолчанию. Проверьте режим, порт, доступ по LAN и защиту от утечек.",
                "V2pn started with default settings. Review the mode, port, LAN access and leak protection.")));
        else if (V2pnBackups.RecoveredDamagedSettings)
            Dispatcher.UIThread.Post(() => ShowToast(ToastKind.Warning, Txt(
                "Настройки восстановлены из копии. Проверьте LAN и маршрут. Управление из командной строки выключено.",
                "Settings recovered. Review LAN and routing. Command-line control is off.")));
        else if (V2pnBackups.LastRestoreSucceeded is bool success)
            Dispatcher.UIThread.Post(() => ShowToast(success ? ToastKind.Success : ToastKind.Warning,
                success ? Txt("Настройки восстановлены. Предыдущая копия доступна в разделе «Откат».","Settings restored. Previous settings are available under Restore.")
                        : Txt("Откат не выполнен. Сохранены текущие настройки.","Restore failed. Current settings were kept.")));
        btnActivity.Click += async (_,_) => await OpenActivityAsync(V2pnWorkGuard.Active ? 3 : V2pnAlwaysOn.On(_config) ? AlwaysOnTab : 1);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        timer.Tick += (_,_) =>
        {
            // Equal results from quiet checks can suppress a property-change notification.
            if (_trayState is { } tray && (tray.Display.Check.IsAvailable || tray.Display.Check.IsFailure)
                && tray.Display.CheckedAt != ViewModel?.StatusBarViewModel.AvailabilityCheckedAt)
            {
                RefreshStatePill();
            }
            else
            {
                RefreshActivity();
            }
        };
        Closed += (_,_) => { timer.Stop(); V2pnHistory.Flush(); };
        timer.Start();
        RefreshActivity();
    }

    private void RefreshActivity()
    {
        if (_wasProtected && !V2pnWorkGuard.Active && V2pnWorkGuard.Pending)
            ShowToast(ToastKind.Info,Txt("Срок защиты истёк. Изменения ждут переподключения.","Protection ended. Changes wait for the next connection."));
        _wasProtected = V2pnWorkGuard.Active;
        var text = new List<string>();
        var details = new List<string> { L.ConnectionLogTip };
        if (_trayState is { } tray && tray.Display.Mode != EV2pnDisplayMode.Off)
        {
            if (CheckLine(tray.Display) is { Length: > 0 } check)
            {
                text.Add(check);
                details.Add(check);
            }
            details.Add(string.Format(L.ObModeSummary, ModeName(tray.Display.Mode)));
            if (SelectedRouteName() is { } route)
            {
                details.Add(string.Format(L.ObRouteSummary, route));
            }
            if (tray.Display.Check.IsAvailable && V2pnHistory.ConnectedSince is { } since)
            {
                var elapsed = DateTimeOffset.Now - since;
                if (elapsed >= TimeSpan.Zero)
                {
                    details.Add(L.ConnectedFor((int)elapsed.TotalHours, elapsed.Minutes));
                }
            }
        }
        if (V2pnAlwaysOn.On(_config))
        {
            text.Add("◆ " + L.AlwaysOn);
            details.Add(L.AlwaysOn);
        }
        if (_wasProtected)
        {
            text.Add("◆ " + UntilText());
            details.Add(Txt("Не прерывать работу", "Work protection") + " · " + UntilText());
        }
        txtActivity.Text = text.Count == 0 ? L.ConnectionLog : string.Join("  ·  ", text);
        var hint = string.Join("\n", details);
        ToolTip.SetTip(btnActivity, hint);
        Avalonia.Automation.AutomationProperties.SetName(btnActivity, hint);
        NotifyTray();
    }

    private async Task<bool> ConfirmWorkChangeAsync()
    {
        if (!V2pnWorkGuard.Active || !V2pnConnectionService.Instance.IsConnected) return true;
        // Asked from the tray panel or by a hotkey, the question needs a window that stays: the panel closes as soon as it
        // loses the focus and takes its dialogs with it, and a hidden window cannot own one.
        var owner = WindowDialog.TryGetOwnerWindow();
        if (!owner.IsVisible || !BelongsToMain(owner))
        {
            ShowHideWindow(true);
            owner = this;
        }
        return await UI.ShowYesNo(owner, Txt("Включено «Не прерывать работу». Изменение может оборвать текущие соединения. Продолжить?",
            "Work protection is on. This may interrupt ongoing connections. Continue?"), Txt("Продолжить","Continue"),danger:true) == ButtonResult.Yes;
    }

    private bool BelongsToMain(Window window)
    {
        for (var w = window; w != null; w = w.Owner as Window)
        {
            if (ReferenceEquals(w, this)) return true;
        }
        return false;
    }

    internal async Task OpenActivityAsync(int tab = 0)
    {
        var panel = new ActivityPanel(this,tab);
        await ShowPopupAsync(panel);
        // This goes on inside the panel's own Closed event, while the window still counts it as open, and the next popup
        // would be refused without a word. One turn of the dispatcher later it is gone.
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
        if (panel.Next != null && !_quitStarted) await panel.Next();
    }

    private sealed partial class ActivityPanel : UserControl, IPopupView
    {
        private readonly MainWindow _host;
        private readonly StackPanel _page = new() { Spacing = 11 };
        private readonly List<Button> _buttons = [];
        private readonly ScrollViewer _scroll;
        private readonly TextBlock _error = Label("", true);
        private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
        private readonly Dictionary<int,(DateTime Start, TimeSpan Cpu, long At)> _cpu = [];

        public Func<Task>? Next { get; private set; }
        public string PopupTitle => Txt("Соединение","Connection");
        public bool ScrollsItself => true;

        public ActivityPanel(MainWindow host,int tab)
        {
            _host = host;
            Width = 680;
            var nav = Row();
            for (var i = 0; i < ActivityLabels.Length; i++)
            {
                var ix = i;
                _buttons.Add(Act(ActivityLabels[i], () => Select(ix)));
                nav.Children.Add(_buttons[i]);
            }
            _scroll = new ScrollViewer { MaxHeight = 440, Content = _page };
            _error.IsVisible = false;
            Content = PopupWindow.WithTabs(nav, _scroll, _error, new Thickness(24,16,24,16));
            _timer.Tick += (_,_) => RefreshProcesses();
            DetachedFromVisualTree += (_,_) => _timer.Stop();
            Select(tab);
        }

        private void Select(int selected)
        {
            _timer.Stop();
            _error.IsVisible = false;
            for (var i=0; i < _buttons.Count; i++)
            {
                _buttons[i].Classes.Remove("ghost");
                _buttons[i].Classes.Set("accent",i == selected);
            }
            _page.Children.Clear();
            _scroll.Offset = default;
            switch (selected)
            {
                case 0: Commands(); break;
                case 1: Timeline(); break;
                case 2: Ranking(); break;
                case 3: Work(); break;
                case 4: Restore(); break;
                case 5: ShowResources(); break;
                case AlwaysOnTab: AlwaysOnPage(); break;
            }
        }

        private void ShowError(string text) { _error.Text=text; _error.IsVisible=true; }
        private void Leave(Func<Task> action) { Next = action; DesktopDialog.Close(this); }
        private static TextBlock Label(string text, bool muted = false)
        {
            var label = new TextBlock { Text=text, TextWrapping=TextWrapping.Wrap, VerticalAlignment=VerticalAlignment.Center };
            if (muted) label.Classes.Add("srowhint");
            return label;
        }
        private void Heading(string text) => _page.Children.Add(new TextBlock { Text=text, FontSize=18,
            FontWeight=FontWeight.SemiBold, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,2) });
        private static WrapPanel Row(params Control[] items)
        {
            var row = new WrapPanel { ItemSpacing = 6, LineSpacing = 6 };
            foreach (var item in items) row.Children.Add(item);
            return row;
        }
        private Button Act(string title, Action run, bool primary=false)
        {
            var b = new Button { Content = title, Classes = { "small" } };
            if (primary) b.Classes.Add("accent");
            b.Bind(ThemeProperty,b.GetResourceObservable("V2Button"));
            b.Click += (_,_) => { try { run(); } catch(Exception ex) { Logging.SaveLog("Activity",ex); ShowError(ResUI.OperationFailed); } };
            return b;
        }

        private void Commands()
        {
            var search = new TextBox { PlaceholderText = Txt("Команда, настройка или сервер…","Command, setting or server…") };
            var list = new StackPanel { Spacing=3 };
            _page.Children.Add(search);
            _page.Children.Add(list);
            var actions = new List<(string Name,Action Action)>
            {
                (Txt("Проверить маршрут сайта или программы","Preview site or app route"), () => Leave(() => _host.OpenRoutesHubAsync())),
                (Txt("Профили и временные правила","Profiles and temporary rules"), () => Leave(() => _host.OpenRoutesHubAsync(3))),
                (Txt("Подключить устройство по LAN","Connect a LAN device"), () => Leave(() => _host.OpenRoutesHubAsync(4))),
                (L.AlwaysOn, () => Select(AlwaysOnTab)),
                (Txt("Не прерывать работу","Protect this session"), () => Select(3)),
                (Txt("История и статистика за неделю","History and weekly report"), () => Select(1)),
                (Txt("Выбрать сервер по качеству","Rank servers by quality"), () => Select(2)),
                (Txt("Диагностика и мой IP","Diagnostics and my IP"), () => Leave(_host.ShowDiagnosticsAsync)),
                (Txt("Загрузка процессора и память","CPU and memory"), () => Select(5)),
                (Txt("Версии и откат настроек","Versions and restore settings"), () => Select(4)),
                (L.Settings, () => Leave(() => { _host.ViewModel?.OptionSettingCmd.Execute().Subscribe(); return Task.CompletedTask; })),
                (L.MenuLog, () => Leave(() => { _host.ShowPage(L.MenuLog,_host.MsgPage); return Task.CompletedTask; })),
                (L.UpdCheckNow, () => Leave(() => { _host.MenuCheckUpdate_Click(null,new RoutedEventArgs()); return Task.CompletedTask; }))
            };
            var prefix = Txt("Выбрать · ","Select · ");
            var servers = new V2pnCommandSearch(_host._sidebar?.ServersHere() ?? [],
                profile => prefix + CountryResolver.ServerName(profile));

            void AddResult(string name, Action action)
            {
                var item = Act(name,action);
                // As text, not as the button's caption: there an underscore marks an access key and disappears ("NL_01").
                item.Content = new TextBlock { Text = Shorten(name,80), TextTrimming = TextTrimming.CharacterEllipsis };
                ToolTip.SetTip(item, name);
                Avalonia.Automation.AutomationProperties.SetName(item, name);
                item.Classes.Add("ghost");
                item.HorizontalAlignment = HorizontalAlignment.Stretch;
                item.HorizontalContentAlignment = HorizontalAlignment.Left;
                list.Children.Add(item);
            }

            void Fill()
            {
                list.Children.Clear();
                var query = search.Text?.Trim() ?? "";
                foreach (var (name, action) in actions)
                    if (name.Contains(query, StringComparison.CurrentCultureIgnoreCase)) AddResult(name, action);
                var remaining = 50 - list.Children.Count;
                if (query.Length > 0)
                {
                    var find = Act("", () => Leave(() => _host.ViewModel?.SearchSettingsAsync(query) ?? Task.CompletedTask));
                    find.Content = new TextBlock { Text = Txt("Искать в настройках   ·   ","Search settings   ·   ") + Shorten(query, 45) };
                    ToolTip.SetTip(find, query);
                    find.HorizontalAlignment = HorizontalAlignment.Stretch;
                    find.HorizontalContentAlignment = HorizontalAlignment.Left;
                    list.Children.Add(find);
                }
                foreach (var (id, name) in servers.Matches(query, remaining))
                    AddResult(name, () => Leave(() => _host.ConnectToAsync(id)));
            }
            search.TextChanged += (_,_) => Fill();
            search.KeyDown += (_,e) =>
            {
                if (e.Key == Key.Down && list.Children.FirstOrDefault() is Button first)
                {
                    e.Handled = true;
                    first.Focus();
                    return;
                }
                if (e.Key==Key.Enter && list.Children.FirstOrDefault() is Button b)
                {
                    e.Handled=true;
                    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            };
            list.KeyDown += (_, e) =>
            {
                if (e.Key is not (Key.Down or Key.Up) || e.Source is not Button button) return;
                var i = list.Children.IndexOf(button) + (e.Key == Key.Down ? 1 : -1);
                if (i < 0) search.Focus();
                else if (i < list.Children.Count) list.Children[i].Focus();
                e.Handled = true;
            };
            Fill();
            Dispatcher.UIThread.Post(()=>search.Focus(),DispatcherPriority.Loaded);
        }

        private void Work()
        {
            Heading(V2pnWorkGuard.Active ? UntilText() : Txt("Не прерывать работу","Protect this session"));
            _page.Children.Add(Label(Txt("Пока режим включён, V2pn откладывает смену параметров активного сервера из подписки и блокирует установку обновлений. Восстановление при сбое продолжает работать. Временные правила истекают в срок. Режим действует до завершения приложения.",
                "Postpone active subscription changes and block update installation. Recovery stays enabled. Temporary rules still expire. Protection ends on app exit."),true));
            void Set(DateTimeOffset until)
            {
                V2pnWorkGuard.Set(until);
                _host.RefreshActivity();
                Select(3);
            }
            _page.Children.Add(Row(
                Act(Txt("1 час","1 hour"),()=>Set(DateTimeOffset.Now.AddHours(1))),
                Act(Txt("4 часа","4 hours"),()=>Set(DateTimeOffset.Now.AddHours(4))),
                Act(Txt("До 08:00","Until 08:00"),()=>Set(DateTime.Today.AddHours(8).AddDays(DateTime.Now.Hour>=8 ? 1 : 0))),
                Act(Txt("До отмены","Until turned off"),()=>Set(DateTimeOffset.MaxValue))));
            if (V2pnWorkGuard.Active) _page.Children.Add(Act(Txt("Завершить защиту","End protection"),()=>Set(default),true));
            if (V2pnWorkGuard.Pending)
            {
                _page.Children.Add(Label(Txt("Параметры подписки изменились. Они вступят в силу при следующем подключении.",
                    "Subscription settings changed. They will apply on the next connection.")));
                if (!V2pnWorkGuard.Active) _page.Children.Add(Act(Txt("Применить с переподключением","Apply and reconnect"),()=>Leave(async () =>
                {
                    if (_host.ViewModel is { } vm && !V2pnWorkGuard.Active && V2pnConnectionService.Instance.IsConnected)
                        await vm.Reload();
                })));
            }
            _page.Children.Add(Label(Txt("В режиме управления инструмент MCP v2pn_protect_work может продлить защиту на 1–60 минут. Агент не может снять её через этот инструмент.",
                "Agents with Control access can extend protection by 1–60 minutes with v2pn_protect_work. They cannot shorten it."),true));
        }

        private static string EventName(V2pnEvent e) => e.Code switch
        {
            "network" => Txt("Изменилась сеть или компьютер вышел из сна","Network changed or computer woke"),
            "restart" => Txt("Повторный запуск после смены сети","Restart after a network change"),
            "start" => Txt("Запуск подключения","Starting connection"),
            "off" => Txt("Отключение","Disconnect"),
            "ready" => Txt("От запуска до успешной проверки","Start to successful check") + $" · {e.Value / 1000.0:0.0} s",
            "recovered" => Txt("Между неудачной и успешной проверкой","Failed to successful check") + $" · {e.Value / 1000.0:0.0} s",
            "ok" => Txt("Успешная проверка","Check passed") + $" · {e.Value} ms",
            "miss" => Txt("Проверка не прошла","Check failed"),
            "failed" => Txt("Ошибка запуска","Start failed"),
            "auto-switch" => Txt("Автоматическая смена сервера","Automatic server change"),
            "port-own" => Txt("Порт удерживает предыдущее ядро V2pn","Previous V2pn core still holds the port"),
            "fallback" => Txt("Возврат к рабочей конфигурации","Restored working configuration"),
            "rejected" => Txt("Новое ядро не прошло проверку","Core update failed validation"),
            "unchanged" => Txt("Подписка обновлена без перезапуска","Subscription updated without restart"),
            "guard" => Txt("Включена защита сессии","Work protection started"),
            "resume" => Txt("Защита сессии снята","Work protection ended"),
            "lease" => Txt("Защита по запросу агента","Agent requested protection") + $" · {e.Value} min",
            "deferred" => Txt("Изменения отложены","Changes postponed"),
            _ => Txt("Событие подключения","Connection event")
        };

        private void Timeline()
        {
            var days = V2pnDay.Week(V2pnHistory.Read(), DateTime.Today);
            var week = new V2pnDay(DateTime.Today, days.SelectMany(d => d.Items).ToArray());
            Heading(Txt("За последние 7 дней","Last 7 days"));
            var summary = Label("");
            var interval = Label("", true);
            var controls = Row();
            var selected = -1;
            var page = 0;
            var buttons = new List<Button>();
            var all = Act(Txt("Вся неделя","Full week"), () => {}, true);
            _page.Children.Add(summary);
            _page.Children.Add(controls);
            _page.Children.Add(interval);
            var area = new StackPanel { Spacing=9 };
            var filter = new ComboBox { ItemsSource = new[] { Txt("Важные события","Highlights"), Txt("Ошибки","Errors"), Txt("Проверки","Checks"), Txt("Обновления","Updates"), Txt("Все события","All events") }, SelectedIndex=0, MinWidth=162 };
            void Fill()
            {
                area.Children.Clear();
                var scope = selected < 0 ? week : days[selected];
                all.Classes.Set("accent", selected < 0);
                for (var i = 0; i < buttons.Count; i++) buttons[i].Classes.Set("accent", i == selected);
                var checks = scope.Passed + scope.Missed;
                var ratio = checks == 0 ? "—" : $"{scope.Passed}/{checks}";
                var volume = scope.Traffic == 0 ? "—" : $"≈ {scope.Traffic / 1024.0:0.0} MB";
                var title = selected < 0 ? Txt("Неделя","Week") : scope.Date.ToString("dd MMM", CultureInfo.CurrentUICulture);
                summary.Text = title + Txt($"    ·    Проверки  {ratio}    ·    Автосмены  {scope.Switches}    ·    Трафик  {volume}",
                    $"    ·    Checks  {ratio}    ·    Switches  {scope.Switches}    ·    Traffic  {volume}");
                interval.Text = !V2pnHistory.Enabled ? Txt("Сбор истории выключен.","Recording is off.")
                    : scope.LastRecovery is long ms
                    ? Txt($"Последняя успешная проверка после сбоя прошла через {ms / 1000.0:0.#} с. Это интервал между проверками.",
                        $"Last recovery check after {ms / 1000.0:0.#} s. This measures the interval between checks.")
                    : Txt("Под датой — доля успешных проверок. Трафик виден при включённой статистике.",
                        "Each date shows the share of checks passed. Traffic needs statistics enabled.");
                var rows = scope.Items.Reverse().Where(e => e.Code!="traffic"
                    && (filter.SelectedIndex switch
                    {
                        0 => e.Code is not ("ok" or "unchanged"),
                        1 => e.Code is "miss" or "port-own" or "failed" or "rejected",
                        2 => e.Code is "miss" or "ok" or "recovered",
                        3 => e.Code is "unchanged" or "deferred" or "rejected",
                        _ => true
                    })).ToList();
                if (rows.Count==0) area.Children.Add(Label(Txt("Здесь пока нет событий.","No matching events yet."),true));
                foreach (var e in rows.Skip(page*30).Take(30))
                {
                    var alert = e.Code is "miss" or "port-own" or "failed" or "rejected";
                    var g = new Grid { ColumnDefinitions = new("128,*") };
                    g.Children.Add(Label(DateTimeOffset.FromUnixTimeSeconds(e.At).LocalDateTime.ToString("dd.MM   HH:mm:ss"),true));
                    var caption = Label((alert ? "●  " : "") + EventName(e));
                    if (alert) caption.FontWeight=FontWeight.SemiBold;
                    Grid.SetColumn(caption,1);
                    g.Children.Add(caption); area.Children.Add(g);
                }
                var actions=Row();
                if (page>0) actions.Children.Add(Act(Txt("Новее","Newer"),()=>{page--;Fill();_scroll.Offset=default;}));
                if (rows.Count>(page+1)*30) actions.Children.Add(Act(Txt("Раньше","Older"),()=>{page++;Fill();_scroll.Offset=default;}));
                area.Children.Add(actions);
            }
            all.Click += (_,_) => { selected = -1; page = 0; Fill(); };
            foreach (var day in days)
            {
                var index = buttons.Count;
                var total = day.Passed + day.Missed;
                var percent = total == 0 ? "—" : day.Missed == 0 ? "100%" : $"{Math.Min(99, (100L * day.Passed + total / 2) / total)}%";
                var button = Act("", () => { selected = index; page = 0; Fill(); });
                var caption = Label(day.Date.ToString("dd.MM"));
                var value = Label(percent);
                value.HorizontalAlignment = HorizontalAlignment.Center;
                if (day.Missed > 0) value.FontWeight = FontWeight.Bold;
                button.Name = "HistoryDay" + index;
                button.Height = 57;
                button.Width = 78;
                button.Padding = new Thickness(5, 2);
                button.Content = new StackPanel { Spacing = 2, Children = { caption, value } };
                var tip = day.Date.ToString("ddd, dd MMM", CultureInfo.CurrentUICulture) + Txt($" · Успешно {day.Passed}, ошибок {day.Missed}",
                    $" · {day.Passed} passed, {day.Missed} failed");
                ToolTip.SetTip(button, tip);
                Avalonia.Automation.AutomationProperties.SetName(button, tip);
                controls.Children.Add(button);
                buttons.Add(button);
            }
            filter.SelectionChanged += (_,_)=>{page=0;Fill();};
            var actions = Row(all, filter, Act(Txt("Обновить","Refresh"),()=>Select(1)));
            var lastMiss = Array.FindLastIndex(days,d => d.Missed > 0);
            if (lastMiss >= 0)
                actions.Children.Add(Act(Txt("Последний сбой","Last failure"), () =>
                {
                    selected = lastMiss;
                    page = 0;
                    filter.SelectedIndex = 1;
                    Fill();
                }));
            _page.Children.Add(actions);
            _page.Children.Add(area);
            Fill();
            _page.Children.Add(new Border { Classes = { "hairline" } });
            _page.Children.Add(Row(Act(Txt("Мой IP","My IP"),()=>Leave(()=>_host.ShowDiagnosticsTabAsync(true))),
                Act(Txt("Диагностика","Diagnostics"),()=>Leave(_host.ShowDiagnosticsAsync)),
                Act(V2pnHistory.Enabled ? Txt("Отключить и очистить","Disable and clear") : Txt("Включить историю","Enable history"),
                    ()=> { if (V2pnHistory.Enabled) Confirm(Txt("Удалить локальную историю за неделю?","Clear local history?"),()=> {V2pnHistory.Reset(false);Select(1);});
                            else
                            {
                                V2pnHistory.Reset(true);
                                // The checks are kept per network; without its key those of this session would count for none.
                                _ = V2pnNetworkId.RefreshAsync();
                                Select(1);
                            } })));
        }

        private void Confirm(string text, Action run)
        {
            var back = _buttons.FindIndex(b=>b.Classes.Contains("accent"));
            _page.Children.Clear(); _scroll.Offset=default;
            _page.Children.Add(Label(text));
            _page.Children.Add(Row(Act(Txt("Отмена","Cancel"),()=>Select(back)),Act(Txt("Подтвердить","Confirm"),run,true)));
        }

        private void Ranking()
        {
            Heading(Txt("Качество в этой сети","Quality on this network"));
            var scores = V2pnHistory.Scores();
            var network=V2pnNetworkId.Current;
            var unmeasured = V2pnQuality.From([]);
            var servers = (_host._sidebar?.ServersHere() ?? []).Select(m=>
            {
                var data = scores.Count == 0 ? default : scores.GetValueOrDefault(V2pnHistory.Key(m.IndexId,network));
                return (Model:m, Q:data.Quality ?? unmeasured, data.Speed);
            }).ToArray();
            var order = new ComboBox { ItemsSource=new[] {Txt("Для работы","Work"),Txt("Самый стабильный","Stability"),
                Txt("Самый быстрый","Latency"),Txt("Для загрузок","Downloads")}, SelectedIndex=0, MinWidth=168 };
            _page.Children.Add(Row(order,Act(Txt("Проверить серверы","Test servers"),()=>Leave(async () =>
            {
                if (_host._sidebar is { } sidebar) await sidebar.PingAllAsync();
            }))));
            var hint=Label("",true);
            _page.Children.Add(hint);
            if (network.Length==0) _page.Children.Add(Label(Txt("Сеть не распознана. Показаны замеры без привязки к сети.","Network unknown. Showing unassigned measurements."),true));
            var rows = new StackPanel { Spacing=6 };
            _page.Children.Add(rows);
            var max=30;
            void Render()
            {
                hint.Text=order.SelectedIndex switch {
                    0=>Txt("Учитываем долю ответов и задержку худших 5% проверок. Чем больше замеров, тем точнее оценка.","Based on success rate and 95th percentile latency. More checks improve confidence."),
                    1=>Txt("Доля успешных проверок с поправкой на число замеров.","Success rate adjusted for sample count."),
                    2=>Txt("Медианная задержка за неделю. Меньше — лучше.","Median latency over seven days. Lower is better."),
                    _=>Txt("Последний замер скорости загрузки за неделю. Тесты скорости запускаются отдельно.","Last download speed this week. Run speed tests separately.")
                };
                rows.Children.Clear();
                var sorted=servers.OrderByDescending(x=>order.SelectedIndex switch {
                    1=>x.Q.Total==0 ? -1 : x.Q.Reliability,
                    2=>x.Q.Median<=0 ? double.MinValue : -x.Q.Median,
                    3=>x.Speed,
                    _=>x.Q.Good==0 ? double.MinValue : x.Q.WorkScore });
                foreach (var x in sorted.Take(max))
                {
                    var grid=new Grid { ColumnDefinitions=new("*,108,Auto"), ColumnSpacing=8 };
                    var id=x.Model.IndexId;
                    var name=CountryResolver.ServerName(x.Model);
                    var title=Label(Shorten(name,40));
                    ToolTip.SetTip(title,name);
                    var detail = x.Q.Total==0 ? Txt("Нет замеров","No samples") :
                        $"{x.Q.Good}/{x.Q.Total}  ·  {(x.Q.Median==0?"—":x.Q.Median+" ms")}";
                    if (order.SelectedIndex==3) detail=x.Speed>0?$"{x.Speed/1000.0:0.##} MB/s":Txt("Нет замера скорости","No speed test");
                    grid.Children.Add(new StackPanel { Children = { title, Label(detail,true) } });
                    var chart=new StackPanel { Orientation=Orientation.Horizontal, Spacing=2, VerticalAlignment=VerticalAlignment.Center };
                    foreach (var sample in x.Q.Samples)
                    {
                        var bar=new Border { Width=5, Height=sample<=0?24:Math.Clamp(4+sample/12,5,24), VerticalAlignment=VerticalAlignment.Bottom,
                            Background=sample<=0?Brushes.IndianRed:Brushes.DarkCyan, CornerRadius=new CornerRadius(1) };
                        ToolTip.SetTip(bar,sample<=0 ? Txt("Нет ответа","No reply") : $"{sample} ms");
                        chart.Children.Add(bar);
                    }
                    Grid.SetColumn(chart,1);grid.Children.Add(chart);
                    var pick=Act(id==_config.IndexId ? Txt("Выбран","Selected") : Txt("Выбрать","Choose"),()=>Leave(()=>_host.ConnectToAsync(id)));
                    pick.IsEnabled=id!=_config.IndexId;
                    Grid.SetColumn(pick,2);grid.Children.Add(pick);
                    rows.Children.Add(grid);
                }
                if (servers.Length==0) rows.Children.Add(Label(Txt("Нет серверов на этой вкладке.","No servers on this tab."),true));
                if (servers.Length>max) rows.Children.Add(Act(Txt("Ещё серверы","More servers"),()=>{max+=30;Render();}));
            }
            order.SelectionChanged+=(_,_)=>Render();
            Render();
        }

        private void Restore()
        {
            Heading(Txt("Версии компонентов","Components"));
            _page.Children.Add(Label($"V2pn  {V2pnInfo.DisplayVersion}    ·    .NET  {Environment.Version}"));
            var versions=Label(Txt("Проверяем локальные файлы…","Reading local files…"),true);
            _page.Children.Add(versions);
            _ = ReadVersions(versions);
            _page.Children.Add(Act(Txt("Открыть обновления","Open updates"),()=>Leave(()=>{_host.MenuCheckUpdate_Click(null,new RoutedEventArgs());return Task.CompletedTask;})));
            Heading(Txt("Точки восстановления","Restore points"));
            _page.Children.Add(Label(Txt("Возврат настроек при следующем запуске. Активный сервер, режим подключения, доступ по LAN и права управления сохраняются. Подписки и база серверов в копию не входят.",
                "Restore settings on next launch. Keeps the server, connection mode, LAN and control permissions. Does not include subscriptions or the server database."),true));
            var saved = Label("", true);
            var pending = V2pnBackups.ScheduledName();
            if (V2pnBackups.Waiting)
            {
                if (pending != null) _page.Children.Add(Label(Txt("При следующем запуске   ","Next launch   ") + PointTime(pending)));
                _page.Children.Add(Act(Txt("Отменить запланированный откат","Cancel pending restore"),()=>{V2pnBackups.Schedule(null);Select(4);},true));
            }
            var create = Act(Txt("Сохранить текущие настройки","Save current settings"),()=>{});
            create.Name = "SaveRestorePoint";
            create.Click += async (_,_) =>
            {
                create.IsEnabled = false;
                try
                {
                    if (await ConfigTextHandler.SaveConfig() == 0 && await Task.Run(() => V2pnBackups.Capture()))
                    {
                        if (!_page.Children.Contains(create)) return;
                        Select(4);
                        _host.ShowToast(ToastKind.Success, Txt("Точка восстановления проверена и сохранена.","Restore point verified and saved."));
                    }
                    else ShowError(ResUI.OperationFailed);
                }
                catch (Exception ex) { Logging.SaveLog("Restore",ex); ShowError(ResUI.OperationFailed); }
                finally { create.IsEnabled = true; }
            };
            _page.Children.Add(create);
            _page.Children.Add(saved);
            _ = LoadPoints(saved, pending);
        }

        private static string PointTime(string name) =>
            DateTime.TryParseExact(name[..18], "yyyyMMdd-HHmmssfff", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AssumeUniversal, out var date) ? date.ToString("dd MMM yyyy   HH:mm:ss", CultureInfo.CurrentUICulture) : "—";

        private async Task LoadPoints(TextBlock status, string? pending)
        {
            try
            {
                var points = await Task.Run(V2pnBackups.List);
                if (!_page.Children.Contains(status)) return;
                status.Text = points.Length == 0 ? Txt("Проверенных копий пока нет.","No verified backups yet.")
                    : Txt($"Проверенные копии   {points.Length}","Verified backups   " + points.Length);
                foreach (var name in points)
                {
                    var t = PointTime(name);
                    var item = Act(t + "     ·     " + (name == pending ? Txt("Запланировано","Scheduled") : Txt("Сравнить и вернуть","Compare and restore")), () =>
                    {
                        var groups = V2pnBackups.Preview(name, _config).Select(key => key.ToLowerInvariant() switch
                        {
                            "uiitem" or "guiitem" or "msguiitem" => Txt("Интерфейс и поведение","Interface and behavior"),
                            "simplednsitem" => "DNS",
                            "routingbasicitem" or "v2pnbypassitem" => Txt("Маршрутизация","Routing"),
                            "checkupdateitem" => Txt("Обновления","Updates"),
                            "globalhotkeys" => Txt("Горячие клавиши","Hotkeys"),
                            "speedtestitem" => Txt("Проверки скорости","Speed tests"),
                            _ => Txt("Параметры подключения и ядра","Connection and core options")
                        }).Distinct().ToArray();
                        var detail = groups.Length == 0 ? Txt("Настройки совпадают.","Settings match.") : string.Join("  ·  ", groups);
                        Confirm(t + "\n\n" + detail + "\n\n" + Txt("Вернуть настройки при следующем запуске? Перед откатом сохраним текущие. Сервер, режим подключения, LAN и права управления сохранятся.",
                            "Restore at the next launch? Current settings will be saved first. The server, mode, LAN and control permissions will stay in place."),
                            ()=>{ V2pnBackups.Schedule(name); Select(4); });
                    });
                    if (name == points[0]) item.Name = "CompareLatestPoint";
                    item.IsEnabled = name != pending;
                    _page.Children.Add(item);
                }
            }
            catch (Exception ex) { Logging.SaveLog("Restore",ex); ShowError(ResUI.OperationFailed); }
        }

        private static async Task ReadVersions(TextBlock label)
        {
            try
            {
                var parts=new List<string>();
                foreach (var type in new[] {ECoreType.Xray,ECoreType.sing_box,ECoreType.mihomo})
                {
                    var version=await V2pnCores.InstalledVersionAsync(type);
                    parts.Add($"{type.ToString().Replace("sing_box","sing-box")}  {version ?? "—"}");
                }
                var assemblies=AppDomain.CurrentDomain.GetAssemblies().Where(a=>!a.IsDynamic).ToArray();
                var packages=new List<string>();
                foreach (var component in new[]{"Avalonia.Base","ReactiveUI","SkiaSharp","YamlDotNet","HarfBuzzSharp","SQLite-net"})
                {
                    var item=assemblies.FirstOrDefault(a=>string.Equals(a.GetName().Name,component,StringComparison.OrdinalIgnoreCase));
                    if (item!=null)
                    {
                        var info=item.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false)
                            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion.Split('+')[0];
                        packages.Add(component+"  "+(info??item.GetName().Version?.ToString()));
                    }
                }
                label.Text=string.Join("    ·    ",parts)+"\n"+string.Join("    ·    ",packages);
            }
            catch(Exception ex) { Logging.SaveLog("Components",ex);label.Text=ResUI.OperationFailed; }
        }

        private readonly StackPanel _processes = new() { Spacing=14 };
        private void ShowResources()
        {
            Heading(Txt("Нагрузка V2pn","V2pn resource usage"));
            _page.Children.Add(Label(Txt("Доля процессора за последние две секунды и физическая память каждого процесса. Обновляется только пока открыт этот экран.",
                "CPU usage over the last two seconds and working set per process. Only refreshes while this page is open."),true));
            _page.Children.Add(_processes);
            _cpu.Clear();
            RefreshProcesses();
            _timer.Start();
        }
        private void RefreshProcesses()
        {
            _processes.Children.Clear();
            foreach (var pid in new int?[] { Environment.ProcessId, CoreManager.Instance.ActiveMainPid, CoreManager.Instance.ActiveHelperPid }.OfType<int>().Distinct())
            {
                try
                {
                    using var p=Process.GetProcessById(pid);
                    var time=System.Diagnostics.Stopwatch.GetTimestamp();
                    var cpu=p.TotalProcessorTime;
                    var start=p.StartTime;
                    var pct="…";
                    if (_cpu.TryGetValue(pid,out var prev) && prev.Start==start)
                    {
                        var seconds=System.Diagnostics.Stopwatch.GetElapsedTime(prev.At,time).TotalSeconds;
                        if(seconds>0) pct=$"{Math.Clamp(100*(cpu-prev.Cpu).TotalSeconds/seconds/Environment.ProcessorCount,0,100):0.0}%";
                    }
                    _cpu[pid]=(start,cpu,time);
                    var line=new Grid { ColumnDefinitions=new("*,130,130") };
                    line.Children.Add(Label(p.ProcessName+"   ·   "+pid));
                    var load=Label("CPU   "+pct);Grid.SetColumn(load,1);line.Children.Add(load);
                    var ram=Label($"{p.WorkingSet64/1048576d:0.0} MB");Grid.SetColumn(ram,2);line.Children.Add(ram);
                    _processes.Children.Add(line);
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                    _processes.Children.Add(Label($"PID {pid}   ·   —",true));
                }
            }
        }
    }
}

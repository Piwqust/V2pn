using Avalonia.Layout;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.ViewModels;
using Process = System.Diagnostics.Process;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    internal static string Txt(string ru,string en) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru" ? ru : en;
    private static string[] ActivityLabels => [Txt("Команды","Commands"), Txt("История","History"),
        Txt("Серверы","Servers"), Txt("Работа","Work"), Txt("Откат","Restore"), Txt("Ресурсы","Resources")];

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
        btnActivity.Click += async (_,_) => await OpenActivityAsync(V2pnWorkGuard.Active ? 3 : 1);
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        timer.Tick += (_,_) => RefreshActivity();
        Closed += (_,_) => { timer.Stop(); V2pnHistory.Flush(); };
        timer.Start();
        RefreshActivity();
    }

    private void RefreshActivity()
    {
        if (_wasProtected && !V2pnWorkGuard.Active && V2pnWorkGuard.Pending)
            ShowToast(ToastKind.Info,Txt("Срок защиты истёк. Изменения ждут переподключения.","Protection ended. Changes wait for the next connection."));
        _wasProtected = V2pnWorkGuard.Active;
        var check = ViewModel?.StatusBarViewModel?.CurrentAvailability;
        var text = new List<string>();
        if (_wasProtected) text.Add("◆ " + UntilText());
        if (V2pnConnectionService.Instance.IsConnected)
        {
            if (V2pnHistory.ConnectedSince is { } since)
            {
                var t = DateTimeOffset.Now - since;
                text.Add($"{(int)t.TotalHours:D2}:{t.Minutes:D2}");
            }
            if (check?.IsAvailable == true) text.Add(check.Time + Txt(" мс"," ms"));
            if (txtRoute.Text is { Length: >0 } route) text.Add(Shorten(route, 26));
        }
        btnActivity.Content = text.Count == 0 ? Txt("История соединения","Connection history") : string.Join("  ·  ",text);
        ToolTip.SetTip(btnActivity,Txt("История и качество соединения   Ctrl+K","History and quality   Ctrl+K"));
        NotifyTray();
    }

    private async Task<bool> ConfirmWorkChangeAsync()
    {
        if (!V2pnWorkGuard.Active || !V2pnConnectionService.Instance.IsConnected) return true;
        return await UI.ShowYesNo(Txt("Включено «Не прерывать работу». Изменение может оборвать текущие соединения. Продолжить?",
            "Work protection is on. This may interrupt ongoing connections. Continue?"), Txt("Продолжить","Continue"),danger:true) == ButtonResult.Yes;
    }

    internal async Task OpenActivityAsync(int tab = 0)
    {
        var panel = new ActivityPanel(this,tab);
        await ShowPopupAsync(panel);
        if (panel.Next != null && !_quitStarted) await panel.Next();
    }

    private sealed class ActivityPanel : UserControl, IPopupView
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
            Content = new StackPanel { Margin = new Thickness(24,16,24,24), Spacing = 15,
                Children = { nav, new Border { Classes = { "hairline" } }, _scroll, _error } };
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
            foreach (var profile in _host._sidebar?.ServersHere() ?? [])
            {
                var id = profile.IndexId;
                actions.Add((Txt("Выбрать · ","Select · ")+CountryResolver.ServerName(profile), () => Leave(() => _host.ConnectToAsync(id))));
            }
            void Fill()
            {
                list.Children.Clear();
                foreach (var (name,action) in actions.Where(a => a.Name.Contains(search.Text?.Trim() ?? "",StringComparison.CurrentCultureIgnoreCase)).Take(50))
                {
                    var item = Act(Shorten(name,80),action);
                    item.Classes.Add("ghost");
                    item.HorizontalAlignment = HorizontalAlignment.Stretch;
                    item.HorizontalContentAlignment = HorizontalAlignment.Left;
                    list.Children.Add(item);
                }
                if (list.Children.Count == 0) list.Children.Add(Label(Txt("Ничего не найдено","No matches"),true));
            }
            search.TextChanged += (_,_) => Fill();
            search.KeyDown += (_,e) =>
            {
                if (e.Key==Key.Enter && list.Children.FirstOrDefault() is Button b)
                {
                    e.Handled=true;
                    b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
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
            var events = V2pnHistory.Read();
            var checks = events.Where(x=>x.Code is "ok" or "miss").ToList();
            var total = events.Where(x=>x.Code == "traffic").Sum(e=>e.Value);
            Heading(Txt("За последние 7 дней","Last 7 days"));
            var ratio = checks.Count == 0 ? "—" : $"{checks.Count(e=>e.Code=="ok")}/{checks.Count}";
            var count = events.Count(e=>e.Code=="auto-switch");
            var volume = total == 0 ? "—" : $"≈ {total / 1024.0:0.0} MB";
            _page.Children.Add(Label(Txt($"Успешных проверок  {ratio}      Автосмен  {count}      Трафик  {volume}",
                $"Checks passed  {ratio}      Server switches  {count}      Traffic  {volume}")));
            _page.Children.Add(Label(Txt("Только локальные события. Трафик учитывается при включённом сборе статистики. Интервалы между проверками не равны длительности обрыва.",
                "Local events only. Traffic needs statistics enabled. Check intervals are not outage duration."),true));
            var area = new StackPanel { Spacing=9 };
            var filter = new ComboBox { ItemsSource = new[] { Txt("Важные события","Highlights"), Txt("Ошибки","Errors"), Txt("Проверки","Checks"), Txt("Обновления","Updates"), Txt("Все события","All events") }, SelectedIndex=0, MinWidth=162 };
            var day = new ComboBox { ItemsSource = new[] { Txt("Вся неделя","Full week") }.Concat(Enumerable.Range(0,7).Select(i=>DateTime.Today.AddDays(-i).ToString("ddd, dd MMM"))).ToArray(), SelectedIndex=0, MinWidth=145 };
            var page=0;
            void Fill()
            {
                area.Children.Clear();
                var start = DateTime.Today.AddDays(1-day.SelectedIndex);
                var rows = events.Reverse().Where(e => e.Code!="traffic" && (day.SelectedIndex < 1 ||
                    DateTimeOffset.FromUnixTimeSeconds(e.At).LocalDateTime.Date == start)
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
            filter.SelectionChanged += (_,_)=>{page=0;Fill();};
            day.SelectionChanged += (_,_)=>{page=0;Fill();};
            _page.Children.Add(Row(day,filter,Act(Txt("Обновить","Refresh"),()=>Select(1))));
            _page.Children.Add(area);
            Fill();
            _page.Children.Add(new Border { Classes = { "hairline" } });
            _page.Children.Add(Row(Act(Txt("Мой IP","My IP"),()=>Leave(()=>_host.ShowDiagnosticsTabAsync(true))),
                Act(Txt("Диагностика","Diagnostics"),()=>Leave(_host.ShowDiagnosticsAsync)),
                Act(V2pnHistory.Enabled ? Txt("Отключить и очистить","Disable and clear") : Txt("Включить историю","Enable history"),
                    ()=> { if (V2pnHistory.Enabled) Confirm(Txt("Удалить локальную историю за неделю?","Clear local history?"),()=> {V2pnHistory.Reset(false);Select(1);});
                            else { V2pnHistory.Reset(true); Select(1); } })));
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
            var servers = (_host._sidebar?.ServersHere() ?? []).Select(m=>
            {
                var data=scores.GetValueOrDefault(V2pnHistory.Key(m.IndexId,network));
                return (Model:m, Q:data.Quality ?? V2pnQuality.From([]), data.Speed);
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
            if (V2pnBackups.Waiting)
                _page.Children.Add(Act(Txt("Отменить запланированный откат","Cancel pending restore"),()=>{V2pnBackups.Schedule(null);Select(4);},true));
            _page.Children.Add(Act(Txt("Сохранить текущие настройки","Save current settings"),()=>
            {
                if (V2pnBackups.Capture()) Select(4); else ShowError(ResUI.OperationFailed);
            }));
            foreach (var name in V2pnBackups.List())
            {
                var t=File.GetLastWriteTime(Path.Combine(V2pnBackups.Folder,name)).ToString("dd MMM yyyy   HH:mm:ss");
                _page.Children.Add(Act(t+"     ·     "+Txt("Восстановить","Restore"),
                    ()=>Confirm(Txt("Восстановить при следующем запуске? Перед откатом сохраним ещё одну копию. ","Restore on next launch? Another backup will be made first. ")+t,
                        ()=>{V2pnBackups.Schedule(name);Select(4);})));
            }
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

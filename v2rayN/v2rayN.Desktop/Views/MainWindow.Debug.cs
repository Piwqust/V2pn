using Avalonia.Automation;
using Avalonia.VisualTree;
using v2rayN.Desktop.Common;
using v2rayN.Desktop.ViewModels;

namespace v2rayN.Desktop.Views;

// The debug window (DebugWindow.cs): only in a development build or with developer mode on. ☰ → "Отладка…" or
// Ctrl+Shift+D (⌘⇧D). What it does to the window goes through these methods.
public partial class MainWindow
{
    private DebugWindow? _debugWindow;
    private MenuItem? _menuDebug;

    private void InitDebug()
    {
        var modifiers = (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control) | KeyModifiers.Shift;
        if (btnAppMenu.Flyout is MenuFlyout menu)
        {
            _menuDebug = new MenuItem { Header = "Отладка…", InputGesture = new KeyGesture(Key.D, modifiers), IsVisible = false };
            _menuDebug.Click += (_, _) => OpenDebugWindow();
            var at = menu.Items.IndexOf(menuClose);
            menu.Items.Insert(Math.Max(0, at - 1), _menuDebug);
            // Developer mode can be switched on while V2pn runs (About → updates).
            menu.Opening += (_, _) => _menuDebug.IsVisible = V2pnPartnerTrust.DebugAllowed;
        }
        // V2PN_DEBUG=1 opens it with the window, for scripted checks (tools/sandbox.ps1 passes the environment on).
        if (Environment.GetEnvironmentVariable("V2PN_DEBUG") == "1")
        {
            Opened += (_, _) => Dispatcher.UIThread.Post(OpenDebugWindow, DispatcherPriority.Background);
        }
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.D && e.KeyModifiers == modifiers && V2pnPartnerTrust.DebugAllowed)
            {
                OpenDebugWindow();
                e.Handled = true;
            }
        };
        InitDebugShots();
        InitDebugPerf();
    }

    // V2PN_PERF=<folder>, where debugging is allowed: a file named hide, show, toggle, minimize or restore dropped
    // into the folder does that to the window, as the tray icon and the taskbar would. Every time the window comes
    // up, a line in <folder>/perf.log says how long it took: until the call returned, until the first frame with the
    // window's content was drawn, and until the window had nothing left to do. The times start at the moment the
    // request reached the window (a tray click, a second start of V2pn), counted on the clock every process of this
    // computer shares, so a script that started a second V2pn can add its own part. tools/showperf.ps1 uses it.
    // "click-<name>" presses the window's control of that name (a button, a menu item, a list item), "tab-<n>" picks
    // the sidebar's tab n, "type" puts the file's text into the first visible empty field of a provider's tab, "link" takes
    // the file's text as a v2pn:// link a site handed over and "back" closes the open page and the windows it owns: each
    // writes how long until its frame and the idle window.
    private string? _perfFolder;
    private long _perfShowAsked;
    private string? _perfShowWhy;

    private void InitDebugPerf()
    {
        var folder = Environment.GetEnvironmentVariable("V2PN_PERF");
        if (folder.IsNullOrEmpty() || !V2pnPartnerTrust.DebugAllowed || !Directory.Exists(folder))
        {
            return;
        }
        _perfFolder = folder;
        InitDebugStalls();
        // A watcher, not a timer: a timer would keep the hidden window's code in memory, and how fast a window that
        // was left alone comes back is what is measured.
        var watcher = new FileSystemWatcher(folder) { EnableRaisingEvents = true };
        watcher.Created += (_, e) =>
        {
            // "show.7" is "show": a script that names each file anew never meets one left from a stalled command.
            var name = Path.GetFileName(e.FullPath);
            var dot = name.IndexOf('.');
            if (dot > 0)
            {
                name = name[..dot];
            }
            if (name is not ("hide" or "show" or "toggle" or "minimize" or "restore" or "back" or "tray" or "traymenu" or "macmenu" or "type" or "link")
                && !name.StartsWith("click-", StringComparison.Ordinal) && !name.StartsWith("tab-", StringComparison.Ordinal)
                && !(OffscreenMode.IsOn && name.StartsWith("panel-", StringComparison.Ordinal)))
            {
                return;
            }
            var asked = System.Diagnostics.Stopwatch.GetTimestamp();
            if (Environment.GetEnvironmentVariable("V2PN_PERF_TRACE") == "1")
            {
                DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} event {Path.GetFileName(e.FullPath)}"));
            }
            Dispatcher.UIThread.Post(() =>
            {
                // macOS may report one new file twice; the first report has taken it.
                if (!File.Exists(e.FullPath))
                {
                    return;
                }
                var waited = System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                var began = System.Diagnostics.Stopwatch.GetTimestamp();
                var text = string.Empty;
                try
                {
                    if (name is "type" or "link")
                    {
                        text = File.ReadAllText(e.FullPath);
                    }
                    File.Delete(e.FullPath);
                }
                catch
                {
                }
                switch (name)
                {
                    case not null when name.StartsWith("panel-", StringComparison.Ordinal) && OffscreenMode.IsOn:
                        if (int.TryParse(name[6..], out var pane))
                        {
                            if (pane is >= 0 and <= AlwaysOnTab) _ = OpenActivityAsync(pane);
                            if (pane is >= 10 and <= 14) _ = OpenRoutesHubAsync(pane-10);
                            if (pane == 20) _ = ShowDiagnosticsAsync();
                            if (pane >= 21) DebugPreview(pane);
                            DebugTraceAction(name, asked);
                        }
                        break;
                    case "hide":
                        ShowHideWindow(false);
                        break;
                    case "minimize":
                        WindowState = WindowState.Minimized;
                        break;
                    case "restore":
                        DebugNoteShowAsked(asked, name);
                        WindowState = _restoreState;
                        break;
                    case "back":
                        foreach (var owned in OwnedWindows.ToList())
                        {
                            owned.Close();
                        }
                        ClosePage();
                        DebugTraceAction(name, asked);
                        break;
                    case "type":
                        // Into the field itself: typing through the system would need the focus, which is the owner's.
                        if (this.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(b => b.IsEffectivelyVisible && editionHost.IsVisualAncestorOf(b)) is { } box)
                        {
                            box.Text = text;
                        }
                        break;
                    case "link":
                        DebugOpenLink(text);
                        break;
                    case "macmenu":
                        DebugToggleTrayMenu(mac: true);
                        DebugTraceAction(name, asked);
                        break;
                    case "traymenu":
                        DebugToggleTrayMenu();
                        DebugTraceAction(name, asked);
                        break;
                    case "tray":
                        DebugToggleTray();
                        DebugTraceAction(name, asked);
                        break;
                    case not null when name.StartsWith("tab-", StringComparison.Ordinal):
                        if (int.TryParse(name[4..], out var tab))
                        {
                            SelectTab((SidebarTab)tab);
                        }
                        DebugTraceAction(name, asked);
                        break;
                    case not null when name.StartsWith("click-", StringComparison.Ordinal):
                        DebugPress(name[6..]);
                        DebugTraceAction(name, asked);
                        break;
                    default:
                        DebugNoteShowAsked(asked, name);
                        ShowHideWindow(name == "show" ? true : null);
                        break;
                }
                // A command that waited for the window's thread, or held it, is a stall worth seeing.
                var took = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
                if (waited > 100 || took > 250)
                {
                    DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} stall {name} waited={waited:0} took={took:0}"));
                }
            });
        };
        Closed += (_, _) => watcher.Dispose();
        // V2PN_PERF_BEAT=<ms>: a thread of its own asks the window's thread for a turn that often and writes down
        // every turn that came late. It keeps the window's thread awake, so it is for finding stalls, not for timing.
        if (int.TryParse(Environment.GetEnvironmentVariable("V2PN_PERF_BEAT"), out var beat) && beat > 0)
        {
            new Thread(() =>
            {
                while (true)
                {
                    Thread.Sleep(beat);
                    var asked = System.Diagnostics.Stopwatch.GetTimestamp();
                    Dispatcher.UIThread.Post(() =>
                    {
                        var waited = System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
                        if (waited > 200)
                        {
                            DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} beat waited={waited:0}"));
                        }
                    });
                }
            })
            { IsBackground = true, Name = "V2pn perf beat" }.Start();
        }
    }

    /// <summary>Presses a named control of the window the way a click would, without moving the mouse or the focus.</summary>
    private void DebugPress(string controlName)
    {
        // A dialog's controls live in a name scope of their own, and a window it owns in a tree of its own; the visual trees reach both.
        var control = this.FindControl<Control>(controlName)
            ?? this.GetVisualDescendants().Concat(OwnedWindows.SelectMany(w => w.GetVisualDescendants()))
                .OfType<Control>().FirstOrDefault(c => c.Name == controlName)
            // What a provider's tab draws has no names in the code, only the words a screen reader says; a question over the
            // window has its buttons' own words, and comes first.
            ?? OwnedWindows.SelectMany(w => w.GetVisualDescendants()).Concat(this.GetVisualDescendants()).OfType<Button>().FirstOrDefault(c => c.IsEffectivelyVisible
                && (Avalonia.Automation.AutomationProperties.GetName(c) ?? c.Content as string) is { } name
                && (name == controlName || name.StartsWith(controlName + ",", StringComparison.Ordinal)))
            ?? (Control?)_tabMenu?.Items.OfType<MenuItem>().FirstOrDefault(i => i.Header as string == controlName);
        switch (control)
        {
            case Button { Flyout: { } flyout } button:
                flyout.ShowAt(button);
                break;
            case Button { Command: { } command } button when command.CanExecute(button.CommandParameter):
                command.Execute(button.CommandParameter);
                break;
            case Button button:
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                break;
            case MenuItem { Command: { } command } item when command.CanExecute(item.CommandParameter):
                command.Execute(item.CommandParameter);
                break;
            case MenuItem item:
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                break;
            case ListBoxItem item:
                item.IsSelected = true;
                break;
            default:
                DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} no control {controlName}"));
                break;
        }
    }

    /// <summary>Times an action the window's thread has just run: until its first frame and until all was idle.</summary>
    private async void DebugTraceAction(string why, long asked)
    {
        try
        {
            if (await DebugFramesAsync(asked) is { } t)
            {
                DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} {why} action returned={t.Returned:0.0} frame={t.Frame:0.0} settled={t.Settled:0.0}"));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(DebugTraceAction), ex);
        }
    }

    /// <summary>
    /// From <paramref name="asked"/>: until the window's thread was free for input again, until the next frame was
    /// drawn, and until layout and the rest had run (context idle) and one more frame was drawn.
    /// </summary>
    private async Task<(double Returned, double Frame, double Settled)?> DebugFramesAsync(long asked)
    {
        static double Ms(long from) => System.Diagnostics.Stopwatch.GetElapsedTime(from).TotalMilliseconds;
        // The rest of what is running (the platform's own call, activation) comes before this continues.
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Send);
        var compositor = Avalonia.Rendering.Composition.ElementComposition.GetElementVisual(this)?.Compositor;
        if (compositor == null)
        {
            return null;
        }
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Input);
        var returned = Ms(asked);
        await compositor.RequestCompositionBatchCommitAsync().Rendered;
        var frame = Ms(asked);
        await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
        await compositor.RequestCompositionBatchCommitAsync().Rendered;
        return (returned, frame, Ms(asked));
    }

    /// <summary>When a request to bring the window up arrived, before the window's thread took it.</summary>
    private void DebugNoteShowAsked(long asked, string why)
    {
        if (_perfFolder != null && _perfShowAsked == 0)
        {
            _perfShowAsked = asked;
            _perfShowWhy = why;
        }
    }

    /// <summary>The window has just become seen (shown from the tray or restored from the taskbar): time it.</summary>
    private async void DebugTraceSeen()
    {
        if (_perfFolder is not { } folder)
        {
            return;
        }
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var asked = _perfShowAsked == 0 ? now : _perfShowAsked;
        var why = _perfShowWhy ?? "window";
        _perfShowAsked = 0;
        _perfShowWhy = null;
        try
        {
            var seen = System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds;
            if (await DebugFramesAsync(asked) is { } t)
            {
                DebugPerfLine(FormattableString.Invariant($"{DateTime.Now:HH:mm:ss.fff} {why} asked={asked} freq={System.Diagnostics.Stopwatch.Frequency} seen={seen:0.0} returned={t.Returned:0.0} frame={t.Frame:0.0} settled={t.Settled:0.0}"));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(DebugTraceSeen), ex);
        }
    }

    private readonly Lock _perfLogGate = new();

    private void DebugPerfLine(string line)
    {
        try
        {
            if (_perfFolder is { } folder)
            {
                lock (_perfLogGate)
                {
                    File.AppendAllText(Path.Combine(folder, "perf.log"), line + Environment.NewLine);
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(DebugPerfLine), ex);
        }
    }

    // V2PN_SHOTS=<folder>, where debugging is allowed: when a file named "shoot" appears in the folder, every open
    // window is drawn into <folder>/window-<n>-<its class>.png and the status item's three pictures into
    // status-<n>.png, then the file goes. For checks on a Mac over ssh, where the screen cannot be captured
    // (tools/mac-sandbox.sh): the windows draw themselves, as tools/shot.ps1 has Windows do.
    private void InitDebugShots()
    {
        var folder = Environment.GetEnvironmentVariable("V2PN_SHOTS");
        if (folder.IsNullOrEmpty() || !V2pnPartnerTrust.DebugAllowed)
        {
            return;
        }
        var trigger = Path.Combine(folder, "shoot");
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(300), DispatcherPriority.Background, (_, _) =>
        {
            if (!File.Exists(trigger))
            {
                return;
            }
            try
            {
                var windows = (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Windows ?? [];
                var n = 0;
                foreach (var window in windows.Where(w => w.IsVisible && w.Bounds.Width > 0 && w.Bounds.Height > 0))
                {
                    // Layout uses the requested working area. Keep one pixel per DIP here:
                    // a scaled render target applies backdrop filters twice in Avalonia.
                    const double scale = 1;
                    var size = new PixelSize((int)(window.Bounds.Width * scale), (int)(window.Bounds.Height * scale));
                    using var bitmap = new RenderTargetBitmap(size, new Vector(96 * scale, 96 * scale));
                    bitmap.Render(window);
                    bitmap.Save(Path.Combine(folder, $"window-{++n}-{window.GetType().Name}.png"), PngBitmapEncoderOptions.Default);
                }
                if (OperatingSystem.IsMacOS())
                {
                    // What Avalonia draws is not all a person sees on a Mac: the title bar's buttons, the popups'
                    // own windows and the way macOS puts them together come only in the system's picture.
                    var real = MacAppUtils.CaptureOwnWindows(folder);
                    Logging.SaveLog($"V2pn debug shots: {real} window(s) as macOS shows them");
                    for (var index = 1; index <= 3; index++)
                    {
                        using var picture = MacStatusIcons.Render(index);
                        picture.Save(Path.Combine(folder, $"status-{index}.png"), PngBitmapEncoderOptions.Default);
                    }
                }
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(InitDebugShots), ex);
            }
            finally
            {
                File.Delete(trigger);
            }
        });
        timer.Start();
    }

    internal void OpenDebugWindow()
    {
        if (!V2pnPartnerTrust.DebugAllowed)
        {
            return;
        }
        if (_debugWindow is { IsVisible: true })
        {
            // Asked for by the person: bringing it forward is the point.
            _debugWindow.Activate();
            return;
        }
        _debugWindow = new DebugWindow(this);
        _debugWindow.Closed += (_, _) => _debugWindow = null;
        _debugWindow.Show(this);
    }

    // Only from the parked developer session. These are unsaved forms on synthetic data.
    private void DebugPreview(int pane)
    {
        if (OffscreenMode.TestScale == null) return;
        var title = string.Concat(Enumerable.Repeat("Long name · Длинное название · ", 6));
        Window? dialog = pane switch
        {
            21 => new OptionSettingWindow { ViewModel = new() },
            22 => new SubSettingWindow { ViewModel = new() },
            23 => new SubEditWindow { ViewModel = new(new SubItem { Remarks = title, Url = "https://example.invalid/profile" }) },
            24 => new ProfilesSelectWindow { ViewModel = new() },
            25 => new AddServerWindow { ViewModel = new(new ProfileItem { Remarks = title, ConfigType = EConfigType.VLESS }) },
            26 => new AddServer2Window { ViewModel = new(new ProfileItem { Remarks = title, ConfigType = EConfigType.Custom }) },
            27 => new AddGroupServerWindow { ViewModel = new(new ProfileItem { Remarks = title, ConfigType = EConfigType.PolicyGroup }) },
            28 => new DNSSettingWindow { ViewModel = new() },
            29 => new RoutingSettingWindow { ViewModel = new() },
            30 => new GlobalHotkeySettingWindow { ViewModel = new() },
            31 => new FullConfigTemplateWindow { ViewModel = new() },
            32 => new PinEditWindow { ViewModel = new(new V2pnPin { Name = title, ServerName = title }) },
            42 => new UpdatesWindow(ViewModel?.CheckUpdateViewModel),
            38 => new MessageBoxDialog("V2pn", title + new string('W', 620), "Оставить текущие настройки подключения", no: "Вернуться к предыдущей версии программы"),
            _ => null
        };
        if (pane == 39) DebugOpenAppearance();
        if (pane == 40) MenuBackupAndRestore_Click(null, new RoutedEventArgs());
        if (pane == 41) _ = ShowPopupAsync(new QrcodeView("https://example.invalid/profile"));
        if (dialog != null) _ = dialog.ShowDialog<bool>(this);
        if (pane == 33) DebugToggleTray();
        if (pane == 34) DebugToast(ToastKind.Error, title + new string('W', 160));
        if (pane == 35) DebugResize(390, 380);
        if (pane == 36) DebugResize(1220, 790);
        if (pane == 37) DebugStartOnboarding();
    }

    internal void DebugToast(ToastKind kind, string text) => ShowToast(kind, text);

    internal void DebugStartOnboarding() => ShowOnboarding(EV2pnFirstRunStep.Servers);

    internal void DebugOpenLink(string text)
    {
        if (V2pnDeepLink.Parse(text.Trim()) is { } link)
        {
            _ = AskToAddLinkAsync(link);
        }
        else
        {
            ShowToast(ToastKind.Warning, "Это не ссылка на подписку: v2pn://add?url=…, happ://add/…, v2raytun://import/…, hiddify://import/…");
        }
    }

    internal void DebugResize(double width, double height)
    {
        if (WindowState != WindowState.Normal)
        {
            WindowState = WindowState.Normal;
        }
        MinHeight = Math.Min(MinHeight, height);
        PlaceWindow(new Size(width, height), null);
    }

    /// <summary>Plain V2pn's light or dark, as the Appearance page sets it (saved, as there).</summary>
    internal void DebugSetMode(bool light)
    {
        if (_themeSettings != null)
        {
            _themeSettings.CurrentTheme = light ? nameof(ETheme.Light) : nameof(ETheme.Dark);
        }
    }

    internal void DebugOpenIp() => _ = ShowPopupAsync(CreateIpInfoView());

    internal void DebugOpenTable() => ShowPage(L.MenuTable, TablePage);

    internal void DebugOpenConnections() => ShowPage(L.MenuClashConnections, ClashConnectionsPage);

    internal void DebugOpenProxies() => ShowPage(L.MenuClashProxies, ClashProxiesPage);

    internal void DebugOpenLog() => ShowPage(L.MenuLog, MsgPage);

    internal void DebugOpenAppearance()
    {
        if (_themeSettings != null)
        {
            _ = ShowPopupAsync(new AppearanceView(_themeSettings));
        }
    }

    internal void DebugUpdateSubscriptions() => ViewModel?.SubUpdateCmd.Execute().Subscribe();

    /// <summary>Asks the partner API again now, instead of at its next turn.</summary>
    internal void DebugRefreshApi()
    {
        _accountAsked = default;
        _statusAsked = default;
        RefreshPartnerAccount();
    }

    internal string DebugApiState()
    {
        if (_apiPartner == null)
        {
            return "API: не спрашивали (в окне нет партнёра с API)";
        }
        var a = _partnerAccount;
        var account = a == null
            ? "account: нет ответа"
            : $"account: тариф {a.Plan ?? "—"}, серверы {a.Healthy?.ToString() ?? "—"} из {a.Total?.ToString() ?? "—"}, устройств {a.Devices?.ToString() ?? "—"}, до {a.Until?.ToString("yyyy-MM-dd") ?? "—"}";
        var status = _partnerIncidents == null ? "status: нет ответа" : $"status: сбоев {_partnerIncidents.Count}";
        var asked = _accountAsked == default ? "ещё не спрашивали" : $"спрошено {(DateTime.UtcNow - _accountAsked).TotalMinutes:0} мин назад";
        return $"API {_apiPartner}: {account}; {status}; {asked}";
    }

    internal string DebugPlanState() => $"план на сцене: {(passHost.IsVisible ? "да" : "нет")} · {_planFit}";

    internal IReadOnlyList<SubItem> DebugSubscriptions() => ViewModel?.ProfilesViewModel.SubItems.Where(s => s.Id.IsNotEmpty()).ToList() ?? [];

    private Window? _debugTray;

    /// <summary>
    /// "tray": the tray panel in a window like Avalonia's tray window, so a script can see it (tools/shot.ps1, title
    /// "V2pn tray") without a click on the real icon; again closes it. Off screen and unfocused in background mode.
    /// </summary>
    private void DebugToggleTray()
    {
        if (_debugTray != null)
        {
            _debugTray.Close();
            _debugTray = null;
            return;
        }
        var window = new Window
        {
            Title = "V2pn tray",
            WindowDecorations = WindowDecorations.None,
            SizeToContent = SizeToContent.WidthAndHeight,
            Background = null,
            TransparencyLevelHint = [WindowTransparencyLevel.Transparent],
            ShowInTaskbar = false,
            ShowActivated = false,
            Topmost = !OffscreenMode.IsOn,
        };
        OffscreenMode.Attach(window);
        window.Content = new TrayPanel(this, () =>
        {
            window.Close();
            _debugTray = null;
        });
        _debugTray = window;
        window.Show();
    }

    private Window? _debugTrayMenu;

    /// <summary>
    /// "traymenu": Avalonia's own tray window, made the way a right click on the icon makes it (with a menu as its
    /// content), to see that TrayMenuPlacement puts the panel in its place. Off screen and unfocused in background mode.
    /// </summary>
    private void DebugToggleTrayMenu(bool mac = false)
    {
        if (_debugTrayMenu != null)
        {
            _debugTrayMenu.Close();
            _debugTrayMenu = null;
            return;
        }
        var type = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "Avalonia.Win32")?.GetType("Avalonia.Win32.TrayIconImpl+TrayPopupRoot");
        if (type == null || Activator.CreateInstance(type, nonPublic: true) is not Window window)
        {
            DebugPerfLine("traymenu: no TrayPopupRoot in this Avalonia");
            return;
        }
        window.Title = "V2pn traymenu";
        window.WindowDecorations = WindowDecorations.None;
        window.SizeToContent = SizeToContent.WidthAndHeight;
        window.Background = null;
        window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        OffscreenMode.Attach(window);
        if (mac)
        {
            // "macmenu": the status item's menu of a Mac, drawn by Avalonia's own tray menu presenter, to read what it holds.
            var presenterType = type.DeclaringType?.GetNestedType("TrayIconMenuFlyoutPresenter", System.Reflection.BindingFlags.NonPublic);
            if (presenterType == null || Activator.CreateInstance(presenterType, nonPublic: true) is not MenuFlyoutPresenter presenter)
            {
                DebugPerfLine("macmenu: no TrayIconMenuFlyoutPresenter in this Avalonia");
                return;
            }
            presenter.ItemsSource = MacStatusMenuPreview().Items;
            if (OperatingSystem.IsWindows()) TrayMenuPlacement.KeepMenuOnce = true;
            window.Content = presenter;
        }
        else
        {
            window.Content = new MenuFlyoutPresenter();
        }
        DebugPerfLine($"traymenu: content is {window.Content?.GetType().Name}");
        _debugTrayMenu = window;
        window.Closed += (_, _) => _debugTrayMenu = null;
        window.Show();
    }
}

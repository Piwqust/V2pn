using v2rayN.Desktop.Common;
using v2rayN.Desktop.Views;

namespace v2rayN.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        if (OperatingSystem.IsMacOS())
        {
            // V2pn: a shortcut written as Ctrl+… is ⌘+… on a Mac. The handlers take either key; this makes the menus
            // show the one a Mac user presses. Registered before any menu is built.
            MenuItem.InputGestureProperty.Changed.AddClassHandler<MenuItem>((item, e) =>
            {
                if (e.NewValue is KeyGesture gesture && gesture.KeyModifiers.HasFlag(KeyModifiers.Control))
                {
                    item.InputGesture = new KeyGesture(gesture.Key, (gesture.KeyModifiers & ~KeyModifiers.Control) | KeyModifiers.Meta);
                }
                else
                {
                    MacShowGesture(item);
                }
            });
            // And they are written the way macOS writes them, "⇧⌘R", where Avalonia would write "⇧+⌘+R".
            MenuItem.TemplateAppliedEvent.AddClassHandler<MenuItem>((item, _) => Dispatcher.UIThread.Post(() => MacShowGesture(item), DispatcherPriority.Loaded));
        }
        AvaloniaXamlLoader.Load(this);
        if (Common.AppBuilderExtension.BundlesCjk)
        {
            // V2pn: elsewhere the system's fonts cover Chinese, Japanese and Korean (see AppBuilderExtension).
            Resources["AppFontFamily"] = new FontFamily($"avares://V2pn/Assets/Fonts#Inter, {Common.AppBuilderExtension.CjkFontFamilyName}");
        }
        Common.SemiRounding.Apply(this);
        Common.Motion.Install(this);
        Common.ScrollFade.Install(); // V2pn: content never ends in a hard cut
        Common.Appearance.Install(this); // V2pn
        Common.Icons.Install(this); // V2pn: before any window resolves its icons
        if (OperatingSystem.IsWindows())
        {
            Common.TrayMenuPlacement.Install(); // V2pn
        }
        if (OperatingSystem.IsMacOS() && !Design.IsDesignMode)
        {
            // V2pn: the app menu's own items. Avalonia reads the menu right after this method and adds Services, Hide
            // and Quit below them; without a menu here it would put "About Avalonia" in their place.
            NativeMenu.SetMenu(this, MacMenus.Menu(
                MacMenus.Item(L.MacAbout, () => TrayWindow?.MacShowAbout()),
                MacMenus.Separator(),
                MacMenus.Item(L.MacSettings, () => TrayWindow?.MacOpenSettings(), new KeyGesture(Key.OemComma, KeyModifiers.Meta)),
                MacMenus.Item(L.MacCheckUpdates, () => TrayWindow?.MacCheckForUpdates())));
        }

        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
<<<<<<< HEAD
        var uptime = System.Diagnostics.Stopwatch.StartNew();
        var errors = new UiErrorBurst();
        // A one-off UI failure can be reported in place. A failing render can throw again on every frame.
        Dispatcher.UIThread.UnhandledException += (_, e) =>
        {
            e.Handled = true;
            var (notify, quit, repeated) = errors.Record(e.Exception, uptime.Elapsed);
            if (quit)
            {
                Logging.SaveLog($"Dispatcher exception burst (last error repeated {repeated} times)", e.Exception);
                Dispatcher.UIThread.Post(() => _ = QuitAfterUiErrorsAsync(), DispatcherPriority.Send);
                return;
            }
            if (!notify)
            {
                return;
            }
            Logging.SaveLog("Dispatcher_UnhandledException", e.Exception);
            try
            {
                TrayWindow?.ShowUnexpectedError(e.Exception);
            }
            catch (Exception ex)
            {
                Logging.SaveLog("Dispatcher_UnhandledException toast", ex);
            }
        };
    }

    private async Task QuitAfterUiErrorsAsync()
    {
        if (TrayWindow is { } window)
        {
            await window.RequestQuitAsync();
        }
        else if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            try
            {
                await AppManager.Instance.AppExitAsync(false).WaitAsync(TimeSpan.FromSeconds(10));
            }
            catch (Exception ex)
            {
                Logging.SaveLog(nameof(QuitAfterUiErrorsAsync), ex);
            }
            finally
            {
                desktop.Shutdown();
            }
        }
=======
        Dispatcher.UIThread.UnhandledException += Dispatcher_UnhandledException;
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216))
    }

    public override void OnFrameworkInitializationCompleted()
    {
        V2pnRunTrail.Phase("window system up");
        var viewLocator = SimpleViewLocator.Instance;
        DataTemplates.Add(viewLocator);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            if (!Design.IsDesignMode)
            {
                AppManager.Instance.InitComponents();
                V2pnRunTrail.Phase("components ready");
                V2pnRunTrail.Begin();
                DataContext = StatusBarViewModel.Instance;
            }

            var mainWindowViewModel = new MainWindowViewModel();
            var mainWindow = (MainWindow)viewLocator.Build(mainWindowViewModel);
            mainWindow.ViewModel = mainWindowViewModel;
            desktop.MainWindow = mainWindow;
            V2pnRunTrail.Phase("window built");

            if (OperatingSystem.IsMacOS())
            {
                Window.KeyDownEvent.AddClassHandler<Window>(OnMacOSKeyDown, RoutingStrategies.Tunnel);
                Current?.TryGetFeature<IActivatableLifetime>()?.Activated += OnMacOSActivated;
                if (!Design.IsDesignMode)
                {
                    MacSetUpMenus(mainWindow);
                }
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

<<<<<<< HEAD
    #region MacOS menus

    private static void MacShowGesture(MenuItem item)
    {
        if (item.InputGesture is { } gesture
            && Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(item).OfType<TextBlock>().FirstOrDefault(t => t.Name == "PART_InputGestureText") is { } text)
        {
            text.Text = MacMenus.FormatGesture(gesture);
        }
    }

    /// <summary>
    /// V2pn: the menus that belong to the app on a Mac. The app menu gets its standard items in the person's
    /// language, the status item its one-colour picture and a menu that the window fills (MainWindow.Mac.cs), and
    /// the Dock a menu of its own.
    /// </summary>
    private void MacSetUpMenus(MainWindow mainWindow)
    {
        try
        {
            if (NativeMenu.GetMenu(this) is { } appMenu)
            {
                MacNameStandardItems(appMenu);
            }
            var dockMenu = new NativeMenu();
            NativeDock.SetMenu(this, dockMenu);
            if (TrayIcon.GetIcons(this)?.FirstOrDefault() is { Menu: { } statusMenu } statusItem)
            {
                MacOSProperties.SetIsTemplateIcon(statusItem, true);
                statusItem.Icon = MacStatusIcons.Get(1);
                // The menu object stays (Avalonia keeps the native menu tied to it); the items written for the tray
                // of Windows and Linux in App.axaml go.
                statusMenu.Items.Clear();
                mainWindow.MacAdoptAppMenus(statusMenu, dockMenu);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(MacSetUpMenus), ex);
        }
    }

    // Avalonia adds these in English whatever the language, and gives Hide Others the keys of Quit plus Option.
    private static void MacNameStandardItems(NativeMenu appMenu)
    {
        foreach (var item in appMenu.Items.OfType<NativeMenuItem>())
        {
            if (item.Menu != null && item.Header == "Services")
            {
                item.Header = L.MacServices;
            }
            else if (item.Gesture is { Key: Key.H, KeyModifiers: KeyModifiers.Meta })
            {
                item.Header = L.MacHide;
            }
            else if (item.Header == "Hide Others")
            {
                item.Header = L.MacHideOthers;
                item.Gesture = new KeyGesture(Key.H, KeyModifiers.Meta | KeyModifiers.Alt);
            }
            else if (item.Header == "Show All")
            {
                item.Header = L.MacShowAll;
            }
            else if (item.Gesture is { Key: Key.Q, KeyModifiers: KeyModifiers.Meta })
            {
                item.Header = L.MacQuit;
            }
        }
    }

    #endregion MacOS menus

    #region MacOS Activation
=======
    #region MacOS

    private static void OnMacOSKeyDown(Window window, KeyEventArgs e)
    {
        if (e.Key == Key.W && e.KeyModifiers == KeyModifiers.Meta)
        {
            e.Handled = true;
            window.Close();
        }
    }
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216))

    private void OnMacOSActivated(object? sender, ActivatedEventArgs args)
    {
        // V2pn: a click on a v2pn:// link (Info.plist claims the scheme). macOS hands it to the running app, also
        // the one it starts for the click, instead of passing it as an argument.
        if (args.Kind == ActivationKind.OpenUri && args is ProtocolActivatedEventArgs protocol)
        {
            if (V2pnDeepLink.Parse(protocol.Uri.OriginalString) is { } link
                && (ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is MainWindow window)
            {
                Dispatcher.UIThread.Post(() => window.QueueAddLink(link));
            }
            return;
        }
        if (args.Kind != ActivationKind.Reopen)
        {
            return;
        }

        if ((ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow is not MainWindow mainWindow)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (MacAppUtils.IsWindowMiniaturized(mainWindow))
            {
                RestoreMacOSAccessoryPolicyAfterMiniaturize(mainWindow);
                mainWindow.ShowHideWindow(true);
                return;
            }

            if (!ConfigTextHandler.Config.UiItem.MacOSShowInDock)
            {
                MacAppUtils.SetActivationPolicyAccessory();
            }

            mainWindow.ShowHideWindow(true);
        });
    }

    private static void RestoreMacOSAccessoryPolicyAfterMiniaturize(MainWindow mainWindow)
    {
        if (ConfigTextHandler.Config.UiItem.MacOSShowInDock)
        {
            return;
        }

        mainWindow
            .GetObservable(Window.WindowStateProperty)
            .Skip(1)
            .Where(state => state != WindowState.Minimized)
            .Take(1)
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => QueueMacOSAccessoryPolicyRestore(mainWindow));
    }

    private static void QueueMacOSAccessoryPolicyRestore(MainWindow mainWindow)
    {
        // AppKit may keep isMiniaturized set until the Dock restore animation finishes.
        DispatcherTimer.RunOnce(() => RestoreMacOSAccessoryPolicy(mainWindow), TimeSpan.FromMilliseconds(300));
    }

    private static void RestoreMacOSAccessoryPolicy(MainWindow mainWindow)
    {
        if (ConfigTextHandler.Config.UiItem.MacOSShowInDock || MacAppUtils.IsWindowMiniaturized(mainWindow))
        {
            return;
        }

        MacAppUtils.SetActivationPolicyAccessory();
        mainWindow.Activate();
        mainWindow.Focus();
    }

    #endregion MacOS

    #region App Event

    private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            if (e.IsTerminating)
            {
                V2pnRunTrail.NoteCrash("CurrentDomain_UnhandledException", ex);
            }
            else
            {
                Logging.SaveLog("CurrentDomain_UnhandledException", ex);
            }
        }
        if (e.IsTerminating)
        {
            ClearOwnProxyBeforeDying();
        }
    }

    /// <summary>
    /// V2pn: the process is going down and its cores go with it. Take V2pn's own system proxy off first,
    /// or Windows keeps sending every program to a dead port until someone notices.
    /// </summary>
    private static void ClearOwnProxyBeforeDying()
    {
        try
        {
            var config = ConfigTextHandler.Config;
            if (config == null || V2pnConnection.IsOff(config))
            {
                return;
            }
            Task.Run(async () => await ServiceLib.Handler.SysProxy.SysProxyHandler.UpdateSysProxy(config, true)).Wait(2000);
            Logging.SaveLog("V2pn: system proxy cleared before an abnormal exit");
        }
        catch
        {
        }
    }

    private void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Logging.SaveLog("TaskScheduler_UnobservedTaskException", e.Exception);
    }

<<<<<<< HEAD
    private static MainWindow? TrayWindow =>
        (Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow as MainWindow;
=======
    private void Dispatcher_UnhandledException(object? sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // An unhandled exception escaping a dispatcher operation on the UI thread
        // terminates the process (SIGABRT on macOS). This is observed when the Mac
        // sleeps/wakes: shutdown- and startup-time callbacks throw while the app is
        // already closing or not fully initialized. Log and keep the process alive.
        try
        {
            Logging.SaveLog("Dispatcher_UnhandledException", e.Exception);
        }
        catch
        {
            // Ignore logging failures
        }
        e.Handled = true;
    }
>>>>>>> 21d85c4c (V2pn: v2rayN 8.0.6 (2951b216))

    private async void MenuAddServerViaClipboardClick(object? sender, EventArgs e)
    {
        try
        {
            // The same path as the window's paste: subscription links are added and downloaded, failures are explained.
            // The window comes up first, so its toasts and the new subscription's spinner are seen.
            if (TrayWindow is { } mainWindow)
            {
                mainWindow.ShowHideWindow(true);
                await mainWindow.AddServerViaClipboardAsync();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("MenuAddServerViaClipboardClick", ex);
        }
    }

    private void MenuToggleConnectionClick(object? sender, EventArgs e)
    {
        TrayWindow?.ToggleConnectionFromTray();
    }

    private async void MenuRouteRussiaClick(object? sender, EventArgs e) => await SelectRouteAsync(RoutingPresetKind.RussiaDirect);

    private async void MenuRouteBlockedClick(object? sender, EventArgs e) => await SelectRouteAsync(RoutingPresetKind.BlockedOnly);

    private async void MenuRouteAllClick(object? sender, EventArgs e) => await SelectRouteAsync(RoutingPresetKind.All);

    private static async Task SelectRouteAsync(RoutingPresetKind kind)
    {
        try
        {
            if (TrayWindow is { } mainWindow)
            {
                await mainWindow.SelectPresetFromTrayAsync(kind);
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("Tray routing preset", ex);
        }
    }

    private async void MenuExit_Click(object? sender, EventArgs e)
    {
        if (TrayWindow is { } window)
        {
            await window.RequestQuitAsync();
        }
    }

    #endregion App Event
}

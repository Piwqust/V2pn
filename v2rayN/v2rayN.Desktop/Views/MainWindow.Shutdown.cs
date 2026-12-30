using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop.Views;

public partial class MainWindow
{
    private IDisposable? _appExitSubscription;
    private IDisposable? _shutdownSubscription;
    private Task? _quitTask;
    private bool _quitStarted => _quitTask != null || _quitDone;
    private bool _quitDone;
    private bool _closeAsking;

    private void InitializeShutdown()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownRequested += OnDesktopShutdownRequested;
        }
        _appExitSubscription = AppEvents.AppExitRequested.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                if (!_quitStarted)
                {
                    SavePlacementForShutdown();
                }
            });
        _shutdownSubscription = AppEvents.ShutdownRequested.AsObservable()
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ => FinishShutdown());
    }

    private void OnDesktopShutdownRequested(object? sender, ShutdownRequestedEventArgs e)
    {
        if (!_quitDone)
        {
            e.Cancel = true;
            _ = RequestQuitAsync(systemShutdown: OperatingSystem.IsWindows());
        }
    }

    internal Task RequestQuitAsync() => RequestQuitAsync(systemShutdown: false);

    private Task RequestQuitAsync(bool systemShutdown) =>
        _quitTask ??= QuitCoreAsync(systemShutdown);

    private async Task QuitCoreAsync(bool systemShutdown)
    {
        var hwnd = systemShutdown && OperatingSystem.IsWindows()
            ? TryGetPlatformHandle()?.Handle ?? IntPtr.Zero
            : IntPtr.Zero;
        if (systemShutdown)
        {
            V2pnRunTrail.MarkWindowsEnding();
        }
        try
        {
            if (hwnd != IntPtr.Zero)
            {
                WindowsShell.BlockShutdown(hwnd, L.ShutdownCleaning);
            }

            // Let Avalonia finish the cancelled close before issuing the final one.
            await Dispatcher.Yield(DispatcherPriority.Normal);
            SavePlacementForShutdown();
            await AppManager.Instance.AppExitAsync(false).WaitAsync(TimeSpan.FromSeconds(10));
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(QuitCoreAsync), ex);
        }
        finally
        {
            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    WindowsShell.UnblockShutdown(hwnd);
                }
            }
            finally
            {
                FinishShutdown();
            }
        }
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (_quitDone)
        {
            base.OnClosing(e);
            return;
        }

        e.Cancel = true;
        base.OnClosing(e);
        if (_quitStarted)
        {
            return;
        }

        if (e.CloseReason is WindowCloseReason.OwnerWindowClosing or WindowCloseReason.WindowClosing)
        {
            if (OperatingSystem.IsWindows())
            {
                _ = CloseFromButtonAsync();
            }
            else
            {
                ShowHideWindow(false);
            }
        }
        else
        {
            _ = RequestQuitAsync(e.CloseReason == WindowCloseReason.OSShutdown && !e.IsProgrammatic);
        }
    }

    private async Task CloseFromButtonAsync()
    {
        if (_closeAsking)
        {
            return;
        }

        _closeAsking = true;
        try
        {
            if (!_config.UiItem.V2pnCloseAsked)
            {
                var answer = await UI.ShowChoice(L.CloseToTrayTitle, L.CloseToTrayBody, L.CloseToTrayHide, L.Quit, icon: "SemiIconShrink");
                if (answer == ButtonResult.None || _quitStarted)
                {
                    return;
                }
                _config.UiItem.Hide2TrayWhenClose = answer == ButtonResult.Yes;
                _config.UiItem.V2pnCloseAsked = true;
                await ConfigTextHandler.SaveConfig();
            }
            if (!_quitStarted)
            {
                if (_config.UiItem.Hide2TrayWhenClose)
                {
                    ShowHideWindow(false);
                }
                else
                {
                    await RequestQuitAsync();
                }
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(CloseFromButtonAsync), ex);
        }
        finally
        {
            _closeAsking = false;
        }
    }

    private async void MenuClose_Click(object? sender, RoutedEventArgs e)
    {
        if (_quitStarted || _closeAsking)
        {
            return;
        }

        _closeAsking = true;
        try
        {
            if (await UI.ShowYesNo(L.QuitConfirm, L.Quit, icon: "SemiIconPower") == ButtonResult.Yes)
            {
                await RequestQuitAsync();
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(MenuClose_Click), ex);
        }
        finally
        {
            _closeAsking = false;
        }
    }

    private void SavePlacementForShutdown()
    {
        try
        {
            StorageUI();
        }
        catch (Exception ex)
        {
            Logging.SaveLog(nameof(StorageUI), ex);
        }
    }

    private void FinishShutdown()
    {
        if (_quitDone)
        {
            return;
        }

        _quitDone = true;
        var desktop = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        try
        {
            if (desktop != null)
            {
                desktop.ShutdownRequested -= OnDesktopShutdownRequested;
            }
            _appExitSubscription?.Dispose();
            _shutdownSubscription?.Dispose();
            _programStartedWait?.Unregister(null);
            _pingTimer.Stop();
            _usageTimer.Stop();
            _recheckTimer?.Stop();
            _obTimer?.Stop();
            StopControl();
        }
        finally
        {
            try
            {
                HotkeyManager.Instance.Dispose();
            }
            finally
            {
                desktop?.Shutdown();
            }
        }
    }
}

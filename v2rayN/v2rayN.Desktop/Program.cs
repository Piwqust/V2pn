using v2rayN.Desktop.Common;
using v2rayN.Desktop.Manager;

namespace v2rayN.Desktop;

internal class Program
{
    public static EventWaitHandle ProgramStarted;
    private static Mutex? _instanceMutex;
    internal static string? LinuxInstanceName { get; private set; }

    // V2pn: started by the sign-in entry (Global.AutostartArg), not by the user.
    public static bool StartedAtSignIn { get; private set; }

    // V2pn: started by v2pnctl (Global.TrayArg): the window stays in the tray whatever "start hidden" says.
    public static bool StartedInTray { get; private set; }

    // V2pn: a v2pn:// (or happ://, v2raytun://, hiddify://) link V2pn was started with; the window asks about it once shown.
    public static V2pnAddLink? StartupLink { get; private set; }

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
<<<<<<< HEAD
        V2pnRunTrail.Phase("runtime up");
        // V2pn started elevated only to put the "only through V2pn" filters in place, or to remove them (the uninstaller).
        if (V2pnAppKillSwitch.TryRunCommand(args, out var killSwitchExit))
        {
            Environment.Exit(killSwitchExit);
            return;
        }

        if (OnStartup(args) == false)
        {
            Environment.Exit(Environment.ExitCode);
            return;
        }
=======
        try
        {
            if (OnStartup(args) == false)
            {
                Environment.Exit(0);
                return;
            }
>>>>>>> 0c0ca7fe (V2pn: v2rayN 8.0.5 (dcf69ec3))

            BuildAvaloniaApp()
                .StartWithClassicDesktopLifetime(args);
        }
        catch (Exception ex)
        {
            // Last line of defense: an unhandled exception raised before the dispatcher
            // unhandled-exception handler is active aborts the process without any trace
            // in the app log (observed on macOS when relaunching right after wake).
            try
            {
                Logging.SaveLog("Unhandled exception during startup or shutdown", ex);
            }
            catch
            {
                // Ignore logging failures
            }
        }
    }

    private static bool OnStartup(string[]? Args)
    {
        if (Utils.IsWindows())
        {
            var exePathKey = Utils.GetMd5(Utils.GetExePath());
            var rebootas = (Args ?? []).Any(t => t == Global.RebootAs);
            ProgramStarted = new EventWaitHandle(false, EventResetMode.AutoReset, exePathKey, out var bCreatedNew);
            if (!rebootas && !bCreatedNew)
            {
                // v2pnctl found no channel, yet V2pn runs (one that predates it): its window must not come up.
                if ((Args ?? []).Any(t => t == Global.TrayArg))
                {
                    return false;
                }
                // A click on a v2pn:// link while V2pn runs: hand the link to the running copy, then wake it.
                if ((Args ?? []).FirstOrDefault(a => V2pnDeepLink.Parse(a) != null) is { } link)
                {
                    V2pnDeepLink.Stash(link);
                }
                WindowsShell.AllowAnyForeground();
                ProgramStarted.Set();
                return false;
            }
        }
        else
        {
            // Keep the named mutex alive for the process lifetime. Discarding the handle lets
            // the runtime finalize it, so the next launch sees no running instance.
            var instanceName = InstanceName();
            _instanceMutex = new Mutex(true, instanceName, out var bOnlyOneInstance);
            if (!bOnlyOneInstance)
            {
                if (OperatingSystem.IsLinux() && !(Args ?? []).Any(t => t == Global.TrayArg || t == Global.AutostartArg)
                    && !LinuxActivation.ForwardAsync(instanceName, Args).GetAwaiter().GetResult())
                {
                    Environment.ExitCode = 1;
                }
                return false;
            }
            if (OperatingSystem.IsLinux())
            {
                LinuxInstanceName = instanceName;
            }
        }

        StartedAtSignIn = (Args ?? []).Any(t => t == Global.AutostartArg);
        StartedInTray = (Args ?? []).Any(t => t == Global.TrayArg);
        StartupLink = V2pnDeepLink.FromArgs(Args);

        if (!AppManager.Instance.InitApp())
        {
            return false;
        }
        V2pnRunTrail.Phase("settings and database read");

        AppManager.Instance.WindowDialog = new WindowDialog();
        V2pnDeepLink.RegisterScheme();
        V2pnUninstallEntry.Refresh();
        // V2pn: v2pnctl on the PATH for a copy that came by an update, not only by the installer.
        V2pnUserPath.Refresh();
        return true;
    }

    /// <summary>
    /// V2pn: one V2pn per data folder, as on Windows, where the lock is named after the program's path. The installed
    /// app keeps its data in the user's folder, so every copy of it is the same V2pn. A copy that keeps its data beside
    /// itself (tools/mac-sandbox.sh, a test build) is its own and can run next to the one in use.
    /// </summary>
    private static string InstanceName() =>
        Utils.HasWritePermission() ? $"V2pn_{Utils.GetMd5(Utils.GetBaseDirectory())}" : "V2pn";

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
           .UsePlatformDetect()
           //.WithInterFont()
           .WithFontByDefault()
#if DEBUG
           .WithDeveloperTools()
#endif
           .LogToTrace()
           .UseReactiveUI(_ => { });

        if (OperatingSystem.IsMacOS())
        {
            var showInDock = Design.IsDesignMode || ConfigTextHandler.Config.UiItem.MacOSShowInDock;
            // V2pn: the process keeps the name its bundle gives it (V2pn; V2pnSandbox for the copy tools/mac-sandbox.sh
            // makes, so the menu bar, the Dock and UI scripting tell it from the installed one). Avalonia would name
            // every copy after Application.Name.
            builder = builder.With(new MacOSPlatformOptions { ShowInDock = showInDock, DisableSetProcessName = true });
        }

        // V2pn: in background mode menus and flyouts are drawn inside their parked window; as separate
        // popup windows they are pushed back onto a monitor.
        if (OperatingSystem.IsWindows() && Common.OffscreenMode.IsOn)
        {
            builder = builder.With(new Win32PlatformOptions { OverlayPopups = true });
        }

        return builder;
    }
}

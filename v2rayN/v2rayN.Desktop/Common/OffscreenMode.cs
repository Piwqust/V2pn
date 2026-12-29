namespace v2rayN.Desktop.Common;

/// <summary>
/// V2pn: with V2PN_BACKGROUND=1 (set by tools/sandbox.ps1) every window opens far off the screen,
/// without taking focus or a taskbar button, so test runs never flash in front of the owner.
/// The windows still render, so tools/shot.ps1 and UI Automation keep working.
/// </summary>
internal static class OffscreenMode
{
    // Far left of any real monitor layout, yet well inside the coordinate range Windows accepts.
    private const int ParkX = -20000;

    public static bool IsOn { get; } = Environment.GetEnvironmentVariable("V2PN_BACKGROUND") == "1";

    // Exercise scaled layouts without changing the user's display settings. Only developer
    // sessions with parked windows can substitute a 1920x1040 working area.
    public static double? TestScale { get; } = IsOn && Environment.GetEnvironmentVariable("V2PN_DEBUG") == "1"
        ? Environment.GetEnvironmentVariable("V2PN_TEST_SCALE") switch
        {
            "100" => 1d, "125" => 1.25, "150" => 1.5, "200" => 2d, _ => (double?)null
        } : null;

    internal static (double Scale, PixelRect Area) WorkArea(Avalonia.Platform.Screen screen) =>
        TestScale is { } scale ? (scale, new PixelRect(0, 0, 1920, 1040))
            : (screen.Scaling > 0 ? screen.Scaling : 1, screen.WorkingArea);

    /// <summary>The position to give a window the app is about to place: the park spot in background mode.</summary>
    // Fixing a position after the move is too late: the window shows there for a frame.
    public static PixelPoint Place(PixelPoint wanted) => IsOn ? new PixelPoint(ParkX, 0) : wanted;

    public static void Attach(Window window)
    {
        if (!IsOn)
        {
            return;
        }
        // Parked windows took the keyboard more than once (2026-12-05 twice, 2026-12-11 once): when one of their own windows
        // closed, Windows made the parked main window the active one, and the owner's typing went into an invisible window.
        // ShowActivated covers only the showing. WS_EX_NOACTIVATE also tells Windows not to bring the window forward when
        // the window in front of it closes or is minimized, and a dialog that is never active does not hand activation to
        // its owner as it closes (Avalonia does that only for the active one). Avalonia adds it each time it sets the styles.
        Win32Properties.AddWindowStylesCallback(window, (style, exStyle) => (style, exStyle | WsExNoActivate));
        Park(window);
        // Window XAML (WindowStartupLocation="CenterScreen" and the like) loads after the base constructor.
        window.Initialized += (_, _) => Park(window);
        // The app re-centres and clamps its windows to a screen after load and on layout changes.
        window.PositionChanged += (_, e) =>
        {
            if (e.Point.X > ParkX / 2)
            {
                window.Position = new PixelPoint(ParkX, 0);
            }
        };
        // A maximized or full-screen window would cover the owner's screen wherever it is parked.
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty
                && window.WindowState is WindowState.Maximized or WindowState.FullScreen)
            {
                window.WindowState = WindowState.Normal;
            }
        };
    }

    private static void Park(Window window)
    {
        window.ShowActivated = false;
        window.ShowInTaskbar = false;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        window.Position = new PixelPoint(ParkX, 0);
    }

    private const uint WsExNoActivate = 0x08000000;
}

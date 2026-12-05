using System.Runtime.InteropServices;

namespace v2rayN.Desktop.Common;

/// <summary>
/// The system's part of a dialog's frame in the dialog's own colours: dark mode, and the border (and the caption, where
/// a window still shows the system's bar) in the dialog's surface colour, so the frame and the window read as one piece
/// in both themes. The dialogs draw their own title bar (DialogFrame). Windows 11 honours the caption, border and text
/// colours; Windows 10 only takes the dark-mode flag.
/// </summary>
internal static class DialogChrome
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmBorderColor = 34;
    private const int DwmCaptionColor = 35;
    private const int DwmTextColor = 36;
    private const int DwmWindowCornerPreference = 33;
    private const int DwmCornerDoNotRound = 1;
    private const int DwmColorNone = unchecked((int)0xFFFFFFFE);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public static void Attach(Window window)
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }
        window.Opened += (_, _) => Apply(window);
        window.ActualThemeVariantChanged += (_, _) => Apply(window);
        // Re-assert on focus changes: the frame is redrawn for the inactive state.
        window.Activated += (_, _) => Apply(window);
        window.Deactivated += (_, _) => Apply(window);
    }

    private static void Apply(Window window)
    {
        var handle = window.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
        if (handle == IntPtr.Zero)
        {
            return;
        }
        try
        {
            var dark = window.ActualThemeVariant == ThemeVariant.Dark || window.ActualThemeVariant.InheritVariant == ThemeVariant.Dark;
            var flag = dark ? 1 : 0;
            DwmSetWindowAttribute(handle, DwmUseImmersiveDarkMode, ref flag, sizeof(int));

            // A window that draws its own edge (DialogFrame) gets none from Windows: no rounding, no border line.
            if (window.Classes.Contains("drawn"))
            {
                var corner = DwmCornerDoNotRound;
                DwmSetWindowAttribute(handle, DwmWindowCornerPreference, ref corner, sizeof(int));
                var none = DwmColorNone;
                DwmSetWindowAttribute(handle, DwmBorderColor, ref none, sizeof(int));
                return;
            }

            if (ColorOf(window, "V2DialogBackground") is { } caption)
            {
                var value = ColorRef(caption);
                DwmSetWindowAttribute(handle, DwmCaptionColor, ref value, sizeof(int));
                DwmSetWindowAttribute(handle, DwmBorderColor, ref value, sizeof(int));
            }
            if (ColorOf(window, "V2Ink") is { } text)
            {
                var value = ColorRef(text);
                DwmSetWindowAttribute(handle, DwmTextColor, ref value, sizeof(int));
            }
        }
        catch (Exception ex)
        {
            Logging.SaveLog("DialogChrome", ex);
        }
    }

    private static Color? ColorOf(Window window, string key) =>
        window.TryFindResource(key, window.ActualThemeVariant, out var value) && value is ISolidColorBrush brush ? brush.Color : null;

    // COLORREF is 0x00BBGGRR.
    private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16);
}

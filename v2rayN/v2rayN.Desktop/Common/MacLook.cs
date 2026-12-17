using Avalonia.Markup.Xaml.Styling;

namespace v2rayN.Desktop.Common;

/// <summary>
/// V2pn's look on a Mac, beside the one drawn for Windows. The window is laid out as the Mac's own apps are: the list
/// runs the window's full height with the window buttons on it, the map fills everything beside it to the edges, and
/// the toolbar floats over both (Views/MainWindow.MacLook.cs). The controls have a Mac's sizes and room around them
/// (Assets/V2pnMacSizes.axaml for the tokens, Assets/V2pnMac.axaml for the classes). What is laid out in code asks here.
/// </summary>
internal static class MacLook
{
    private static Dictionary<string, object>? _sizes;
    private static bool _installed;

    /// <summary>The look is on: always on a Mac; elsewhere only for a picture of it (V2PN_MAC_LOOK=1).</summary>
    public static bool On { get; } = OperatingSystem.IsMacOS() || Environment.GetEnvironmentVariable("V2PN_MAC_LOOK") == "1";

    /// <summary>The look's own sizes by token name; empty elsewhere.</summary>
    public static IReadOnlyDictionary<string, object> Sizes => On
        ? _sizes ??= LoadSizes()
        : System.Collections.ObjectModel.ReadOnlyDictionary<string, object>.Empty;

    /// <summary>Adds the look's styles to the app, once. The tokens go into Appearance's own dictionary.</summary>
    public static void Install(Application app)
    {
        if (!On || _installed)
        {
            return;
        }
        _installed = true;
        app.Styles.Add(new StyleInclude(new Uri("avares://V2pn/")) { Source = new Uri("avares://V2pn/Assets/V2pnMac.axaml") });
    }

    private static Dictionary<string, object> LoadSizes()
    {
        var include = new ResourceInclude(new Uri("avares://V2pn/")) { Source = new Uri("avares://V2pn/Assets/V2pnMacSizes.axaml") };
        var sizes = new Dictionary<string, object>();
        if (include.Loaded is ResourceDictionary dictionary)
        {
            foreach (var key in dictionary.Keys.OfType<string>())
            {
                if (dictionary.TryGetResource(key, null, out var value) && value != null)
                {
                    sizes[key] = value;
                }
            }
        }
        return sizes;
    }

    /// <summary><paramref name="regular"/>, or <paramref name="mac"/> in the Mac look.</summary>
    public static T Pick<T>(T regular, T mac) => On ? mac : regular;

    /// <summary>The toolbar over the main window: as tall as the one macOS gives its own apps.</summary>
    public const double Toolbar = 52;

    /// <summary>The same in the one-column window, which is short on height.</summary>
    public const double MiniToolbar = 44;

    /// <summary>The title bar of the other windows (settings, the editors).</summary>
    public const double DialogBar = 40;

    /// <summary>Where the window's close, minimize and zoom buttons end, with room after them.</summary>
    public const double WindowButtons = 84;

    /// <summary>
    /// The main window's size the first time. On a 14 inch MacBook (1512 by 982 points) it leaves the desktop and the
    /// window behind it in sight.
    /// </summary>
    public static Size Window => Pick(new Size(1280, 800), new Size(1120, 720));

    /// <summary>The size a dialog was drawn for, in this look: its rows are a little lower, so it is a little smaller.</summary>
    public static double Dialog(double designed) =>
        On && !double.IsNaN(designed) && !double.IsInfinity(designed) ? Math.Round(designed * 0.94) : designed;
}

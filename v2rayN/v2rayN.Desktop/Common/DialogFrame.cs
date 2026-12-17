using System.Runtime.CompilerServices;
using Avalonia.Controls.Chrome;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using DialogHostAvalonia;
using Path = Avalonia.Controls.Shapes.Path;

namespace v2rayN.Desktop.Common;

/// <summary>
/// V2pn's windows other than the main one (settings, updates, DNS, rule sets, subscriptions, the editors, the
/// questions) are built like the main window: a tray with the title bar on it (V2pn's mark, the window's name, the
/// caption buttons) and the content on raised panels, 10 apart, with the main window's 18 px corners. A window with a
/// navigation column has two panels, the column and the page; any other has one.
/// On Windows the window draws its own edge: its corners are rounded by 24 (Windows gives 8 at most) and it casts its
/// own shadow, inside a transparent margin round it where the pointer resizes the window, as the system's invisible
/// borders do. Maximized, the margin and the corners go. Elsewhere the system's frame stays.
/// A Mac keeps its frame and its window buttons too, but not the grey strip it paints behind them: the window is one
/// surface, with its name in the middle of the bar, and a navigation column runs up behind the buttons, as in the
/// Mac's own Settings (BuildMac, ApplyMac).
/// A question (MessageBoxDialog) is bare: the drawn edge without the tray, the bar or a panel, as its own header is
/// its title bar (ApplyBare).
/// Decided from prototypes: docs/internal/DIALOG-FRAME.ru.md.
/// </summary>
internal static class DialogFrame
{
    public const double BarHeight = 40;
    // Between the panels and from the window's edge, as in the main window (MainWindow.axaml, gridBody).
    private const double Gap = 10;
    // Room round a drawn window for its shadow (V2WindowShadow fits in it); the pointer resizes the window there.
    private const double ShadowMargin = 24;
    // How far a resize grip reaches into the window past its edge, as the system's do.
    private const double GripInset = 4;

    private const string RootClass = "dialogframe";

    // A window's own content and what was built round it; Applied once the window itself was set up for it.
    private sealed class Frame
    {
        public required Control Body { get; init; }
        public Control Layer { get; init; } = null!;
        public Panel? Root { get; init; }
        public Panel? Outer { get; init; }
        public bool Bare { get; init; }
        public bool Applied { get; set; }
    }

    private static readonly ConditionalWeakTable<Window, Frame> Frames = new();

    // The windows whose XAML lays out its two panels itself (Border.settingsnav and Border.framepanel).
    // Known by type: the frame is built before the content has been filled in.
    private static bool HasOwnPanels(Window window) =>
        window is Views.OptionSettingWindow or Views.RoutingSettingWindow or Views.SubSettingWindow;

    /// <summary>
    /// Builds the frame round the window's content. Call as soon as the content is assigned: XAML assigns it
    /// empty and fills it afterwards, so every control is styled once, where it stays. Moved into the frame
    /// later, the whole content was detached and styled a second time (a third of the time Settings took to open).
    /// </summary>
    public static void Wrap(Window window)
    {
        if (Frames.TryGetValue(window, out _) || window.Content is not Control body)
        {
            return;
        }
        Build(window, body);
    }

    /// <summary>
    /// For a window whose content is built in code: it goes straight into the frame, never into the window first,
    /// where it would be styled for nothing.
    /// </summary>
    public static void SetContent(Window window, Control body)
    {
        Build(window, body);
    }

    private static void Build(Window window, Control body)
    {
        if (OperatingSystem.IsMacOS())
        {
            BuildMac(window, body);
            return;
        }
        // A window with a navigation column lays out its two panels itself; any other gets one panel round all its
        // content.
        var root = new Panel { Classes = { RootClass } };
        Control layer = body;
        Border? panel = null;
        if (!HasOwnPanels(window))
        {
            panel = new Border();
            panel.Classes.Add("framepanel");
            layer = panel;
        }
        var drawn = OperatingSystem.IsWindows();
        var outer = drawn ? Edge(window, root) : null;
        // Remembered first: the assignments below change the content again.
        Frames.Add(window, new Frame { Body = body, Layer = layer, Root = root, Outer = outer });

        window.Content = null;
        if (panel != null)
        {
            panel.Child = body;
        }
        root.Children.Add(layer);
        window.Content = outer ?? (Control)root;
    }

    /// <summary>
    /// Gives <paramref name="window"/> V2pn's frame: call once its content is in place, before it is shown.
    /// </summary>
    public static bool Apply(Window window)
    {
        Wrap(window);
        if (!Frames.TryGetValue(window, out var frame) || frame.Bare)
        {
            return false;
        }
        if (frame.Applied)
        {
            return true;
        }
        frame.Applied = true;
        if (OperatingSystem.IsMacOS())
        {
            ApplyMac(window, frame);
            return true;
        }
        var drawn = OperatingSystem.IsWindows();

        window.ExtendClientAreaToDecorationsHint = true;
        window.ExtendClientAreaTitleBarHeightHint = BarHeight;
        window.WindowDecorations = drawn ? WindowDecorations.None : WindowDecorations.BorderOnly;
        window.Classes.Add("framed");
        if (drawn)
        {
            window.Classes.Add("drawn");
            window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
            window.Background = Brushes.Transparent;
            Grow(window, ShadowMargin * 2);
        }

        // The panels start below the bar and keep the gap to the edges. A DialogHost keeps the whole window, so
        // that its scrim covers the tray too; its content moves in instead.
        var inset = frame.Layer is DialogHost { Content: Control hosted } ? hosted : frame.Layer;
        inset.Margin += new Thickness(Gap, BarHeight, Gap, Gap);

        frame.Root!.Children.Add(Bar(window));
        if (frame.Outer != null && window.CanResize)
        {
            AddGrips(window, frame.Outer);
        }
        FollowFocus(window);
        return true;
    }

    private static void BuildMac(Window window, Control body)
    {
        var root = new Panel { Classes = { "macframe" } };
        Frames.Add(window, new Frame { Body = body, Layer = body, Root = root });
        window.Content = null;
        root.Children.Add(body);
        window.Content = root;
    }

    private static void ApplyMac(Window window, Frame frame)
    {
        const double bar = MacLook.DialogBar;
        // The system's own bar, 28 points, was outside the size the window was drawn for; this one is inside it.
        if (window.SizeToContent is not (SizeToContent.Height or SizeToContent.WidthAndHeight) && !double.IsNaN(window.Height))
        {
            window.Height += bar;
        }
        window.MinHeight += window.MinHeight > 0 ? bar : 0;
        window.ExtendClientAreaToDecorationsHint = true;
        window.ExtendClientAreaTitleBarHeightHint = bar;
        window.Classes.Add("framed");
        window.Classes.Add("mac");

        var strip = new Grid { Height = bar, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent };
        strip.Classes.Add("dialogbar");
        WindowDecorationProperties.SetElementRole(strip, WindowDecorationsElementRole.TitleBar);
        var title = new TextBlock { IsHitTestVisible = false };
        title.Classes.Add("dialogbartitle");
        title.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));
        strip.Children.Add(title);
        var nav = HasOwnPanels(window)
            ? frame.Body.GetLogicalDescendants().OfType<Border>().FirstOrDefault(b => b.Classes.Contains("settingsnav"))
            : null;
        if (nav?.Parent is Panel columns)
        {
            // The navigation keeps its place behind the window buttons (Panel.macframe Border.settingsnav); the page
            // beside it starts under the bar. The name stands over the navigation.
            foreach (var page in columns.Children.Where(c => c != nav))
            {
                page.Margin += new Thickness(0, 28, 0, 0);
            }
            title.HorizontalAlignment = HorizontalAlignment.Left;
            title.Margin = new Thickness(MacLook.WindowButtons, 0, 0, 0);
        }
        else
        {
            var inset = frame.Layer is DialogHost { Content: Control hosted } ? hosted : frame.Layer;
            inset.Margin += new Thickness(0, bar, 0, 0);
            title.HorizontalAlignment = HorizontalAlignment.Center;
            title.Margin = new Thickness(MacLook.WindowButtons, 0);
        }
        frame.Root!.Children.Add(strip);
        MacButtonOrder(frame.Body);
        FollowFocus(window);
        MacAppUtils.KeepWindowButtonsCentred(window, bar);
    }

    /// <summary>A Mac's dialogs end with the button that does it; the one that does not stands before it.</summary>
    public static void MacButtonOrder(Control body)
    {
        foreach (var footer in body.GetLogicalDescendants().OfType<StackPanel>().Where(p => p.Classes.Contains("footer")).ToList())
        {
            var buttons = footer.Children.ToList();
            buttons.Reverse();
            footer.Children.Clear();
            footer.Children.AddRange(buttons);
        }
    }

    /// <summary>The drawn edge of a question, built as soon as its content is assigned (see <see cref="Wrap"/>).</summary>
    public static void WrapBare(Window window)
    {
        if (!OperatingSystem.IsWindows() || Frames.TryGetValue(window, out _) || window.Content is not Control body)
        {
            return;
        }
        var outer = Edge(window, null);
        Frames.Add(window, new Frame { Body = body, Layer = body, Outer = outer, Bare = true });
        window.Content = null;
        ((Border)((Border)outer.Children[0]).Child!).Child = body;
        window.Content = outer;
    }

    /// <summary>
    /// A window that is its own title bar (a question): on Windows, the drawn edge round its content on the dialog
    /// surface, without the tray, the bar or a panel; its content marks where it is dragged and closed
    /// (WindowDecorationProperties). True when the edge is drawn; elsewhere the window keeps the system's frame,
    /// so its own close button is not needed.
    /// </summary>
    public static bool ApplyBare(Window window)
    {
        WrapBare(window);
        if (OperatingSystem.IsMacOS())
        {
            // A Mac's questions have no window buttons and no bar: the header is what is dragged, the answers close it.
            window.ExtendClientAreaToDecorationsHint = true;
            window.ExtendClientAreaTitleBarHeightHint = MacLook.DialogBar;
            window.Classes.Add("framed");
            window.Classes.Add("mac");
            if (window.Content is Control body)
            {
                MacButtonOrder(body);
            }
            window.Opened += (_, _) => MacAppUtils.HideWindowButtons(window);
            return false;
        }
        if (!Frames.TryGetValue(window, out var frame) || !frame.Bare)
        {
            return false;
        }
        if (frame.Applied)
        {
            return true;
        }
        frame.Applied = true;
        window.ExtendClientAreaToDecorationsHint = true;
        window.WindowDecorations = WindowDecorations.None;
        window.Classes.Add("framed");
        window.Classes.Add("drawn");
        window.Classes.Add("bare");
        window.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        window.Background = Brushes.Transparent;
        Grow(window, ShadowMargin * 2);
        if (window.CanResize)
        {
            AddGrips(window, frame.Outer!);
        }
        FollowFocus(window);
        return true;
    }

    // The drawn edge: two borders, the outer one casting the shadow, the inner one clipping to the corners (a clip
    // on the outer one would cut its shadow off), in the transparent margin that resizes the window. The content
    // may come later.
    private static Panel Edge(Window window, Control? content)
    {
        var clip = new Border { Child = content, ClipToBounds = true };
        clip.Classes.Add("dialogwindowclip");
        var edge = new Border { Child = clip, Margin = new Thickness(ShadowMargin) };
        edge.Classes.Add("dialogwindow");
        var outer = new Panel();
        outer.Children.Add(edge);
        window.PropertyChanged += (_, e) =>
        {
            if (e.Property == Window.WindowStateProperty)
            {
                // Maximized or full screen, the window fills the screen: no margin, no corners, no shadow.
                var filled = window.WindowState is WindowState.Maximized or WindowState.FullScreen;
                window.Classes.Set("maximized", filled);
                edge.Margin = filled ? default : new Thickness(ShadowMargin);
            }
        };
        return outer;
    }

    // The caption buttons and the shadow follow the window's focus, as the main window's do.
    private static void FollowFocus(Window window)
    {
        window.Activated += (_, _) => window.Classes.Set("inactive", false);
        window.Deactivated += (_, _) => window.Classes.Set("inactive", true);
    }

    /// <summary>The window's own content, under V2pn's frame when the window has one.</summary>
    public static object? Body(Window? window) =>
        window != null && Frames.TryGetValue(window, out var frame) ? frame.Body : window?.Content;

    // The margin is the window's too: its design size grows by it, so the drawn window keeps that size.
    private static void Grow(Window window, double by)
    {
        if (!double.IsNaN(window.Width))
        {
            window.Width += by;
        }
        if (!double.IsNaN(window.Height) && window.SizeToContent is not (SizeToContent.Height or SizeToContent.WidthAndHeight))
        {
            window.Height += by;
        }
        if (window.MinWidth > 0)
        {
            window.MinWidth += by;
        }
        if (window.MinHeight > 0)
        {
            window.MinHeight += by;
        }
        if (!double.IsInfinity(window.MaxWidth))
        {
            window.MaxWidth += by;
        }
    }

    // The transparent margin resizes the window: its edges and corners, a little past the drawn edge.
    private static void AddGrips(Window window, Panel outer)
    {
        const double reach = ShadowMargin + GripInset;
        (WindowEdge Edge, HorizontalAlignment H, VerticalAlignment V, StandardCursorType Cursor)[] grips =
        [
            (WindowEdge.West, HorizontalAlignment.Left, VerticalAlignment.Stretch, StandardCursorType.LeftSide),
            (WindowEdge.East, HorizontalAlignment.Right, VerticalAlignment.Stretch, StandardCursorType.RightSide),
            (WindowEdge.North, HorizontalAlignment.Stretch, VerticalAlignment.Top, StandardCursorType.TopSide),
            (WindowEdge.South, HorizontalAlignment.Stretch, VerticalAlignment.Bottom, StandardCursorType.BottomSide),
            (WindowEdge.NorthWest, HorizontalAlignment.Left, VerticalAlignment.Top, StandardCursorType.TopLeftCorner),
            (WindowEdge.NorthEast, HorizontalAlignment.Right, VerticalAlignment.Top, StandardCursorType.TopRightCorner),
            (WindowEdge.SouthWest, HorizontalAlignment.Left, VerticalAlignment.Bottom, StandardCursorType.BottomLeftCorner),
            (WindowEdge.SouthEast, HorizontalAlignment.Right, VerticalAlignment.Bottom, StandardCursorType.BottomRightCorner),
        ];
        // A corner grip covers the curve of the corner too; an edge grip stops where the corners' begin.
        const double cornerSize = reach + 20;
        foreach (var (edge, h, v, cursor) in grips)
        {
            var corner = h != HorizontalAlignment.Stretch && v != VerticalAlignment.Stretch;
            var grip = new Border
            {
                Background = Brushes.Transparent,
                Cursor = new Cursor(cursor),
                HorizontalAlignment = h,
                VerticalAlignment = v,
                Width = h == HorizontalAlignment.Stretch ? double.NaN : corner ? cornerSize : reach,
                Height = v == VerticalAlignment.Stretch ? double.NaN : corner ? cornerSize : reach,
                Margin = corner ? default
                    : h == HorizontalAlignment.Stretch ? new Thickness(cornerSize, 0)
                    : new Thickness(0, cornerSize),
            };
            grip.Classes.Add("dialoggrip");
            grip.PointerPressed += (_, e) =>
            {
                if (e.GetCurrentPoint(grip).Properties.IsLeftButtonPressed && window.WindowState == WindowState.Normal)
                {
                    window.BeginResizeDrag(edge, e);
                    e.Handled = true;
                }
            };
            outer.Children.Add(grip);
        }
    }

    private static Grid Bar(Window window)
    {
        var bar = new Grid
        {
            Height = BarHeight,
            VerticalAlignment = VerticalAlignment.Top,
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            Background = Brushes.Transparent,
        };
        bar.Classes.Add("dialogbar");
        WindowDecorationProperties.SetElementRole(bar, WindowDecorationsElementRole.TitleBar);

        // V2pn's mark and the window's name, as the main window shows "V2pn". Not clickable: the bar drags there too.
        var mark = new Path { Width = 17, Height = 18, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center };
        mark.Bind(Path.DataProperty, mark.GetResourceObservable("V2BrandFork"));
        mark.Bind(Avalonia.Controls.Shapes.Shape.FillProperty, mark.GetResourceObservable("V2Accent"));
        var title = new TextBlock();
        title.Classes.Add("dialogbartitle");
        title.Bind(TextBlock.TextProperty, window.GetObservable(Window.TitleProperty));
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            Margin = new Thickness(18, 0, 12, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Children = { mark, title },
        };
        brand.Classes.Add("dialogbrand");
        bar.Children.Add(brand);

        // Only a window that can be resized can be maximized; one with an owner cannot be minimized on its own.
        if (window.CanResize)
        {
            var icon = Icon("SemiIconMaximize");
            var maximize = Caption(icon, L.Maximize, WindowDecorationsElementRole.MaximizeButton);
            maximize.Click += (_, _) => window.WindowState = window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            window.PropertyChanged += (_, e) =>
            {
                if (e.Property == Window.WindowStateProperty)
                {
                    var maximized = window.WindowState == WindowState.Maximized;
                    // A new binding replaces the icon's previous one.
                    icon.Bind(PathIcon.DataProperty, icon.GetResourceObservable(maximized ? "SemiIconCopy" : "SemiIconMaximize"));
                    ToolTip.SetTip(maximize, maximized ? L.Restore : L.Maximize);
                    Avalonia.Automation.AutomationProperties.SetName(maximize, maximized ? L.Restore : L.Maximize);
                }
            };
            Grid.SetColumn(maximize, 1);
            bar.Children.Add(maximize);
        }

        var close = Caption(Icon("SemiIconClose"), L.Close, WindowDecorationsElementRole.CloseButton);
        close.Classes.Add("close");
        close.Click += (_, _) => window.Close();
        Grid.SetColumn(close, 2);
        bar.Children.Add(close);
        return bar;
    }

    private static PathIcon Icon(string key)
    {
        var icon = new PathIcon();
        icon.Classes.Add("i14");
        icon.Bind(PathIcon.DataProperty, icon.GetResourceObservable(key));
        return icon;
    }

    private static Button Caption(PathIcon icon, string name, WindowDecorationsElementRole role)
    {
        var button = new Button { Content = icon, Focusable = false };
        button.Classes.Add("caption");
        button.Bind(StyledElement.ThemeProperty, button.GetResourceObservable("V2Caption"));
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        ToolTip.SetTip(button, name);
        WindowDecorationProperties.SetElementRole(button, role);
        return button;
    }
}
